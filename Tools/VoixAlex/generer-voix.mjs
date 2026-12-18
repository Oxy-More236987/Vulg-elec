// Voix d'Alex (phase 1) : genere avec ElevenLabs toutes les repliques de repliques.json
// et les depose dans Assets/VulgElec/Phase1/Voix (Alex_<id>.mp3). Unity les relie tout seul aux repliques
// des qu'il reprend la main (Phase1VoixImport), sinon : menu Vulg'elec > Phase 1 > Voix d'Alex : relier.
//
// Installation (une fois) :   cd Tools/VoixAlex && npm install
// Cle d'API (jamais commitee) : fichier Tools/VoixAlex/.env.local contenant ELEVENLABS_API_KEY=...
//                               (ou variable d'environnement ELEVENLABS_API_KEY)
// Utilisation :
//   node generer-voix.mjs              genere les voix manquantes ou dont le texte/les reglages ont change
//   node generer-voix.mjs --essai      genere seulement la 1re replique dans Tools/VoixAlex/essai.mp3
//   node generer-voix.mjs --simuler    affiche ce qui serait genere et le nombre de credits, sans rien envoyer
//   node generer-voix.mjs --forcer     regenere tout
//   node generer-voix.mjs --ids accueil_0,accueil_1
//   node generer-voix.mjs --manifeste repliques-parcours.json --etat etat-parcours.json
//                                      genere les voix d'un autre manifeste (ex. parcours du reseau, phase 2)
//
// Un manifeste peut donner "prefixe" (nom des fichiers, "Alex_" par defaut) et, par replique,
// "voix" (Voice ID propre a cette replique, sinon reglages.voiceId).
//
// repliques.json est ecrit par Unity (textes, contexte, voix et reglages de ProjectSettings/Phase1VoixAlex.asset).
// etat.json garde l'empreinte de chaque voix generee : on peut interrompre (Ctrl+C) et relancer sans
// repayer ce qui est deja fait.

import fs from "node:fs";
import path from "node:path";
import process from "node:process";
import { fileURLToPath } from "node:url";
import dotenv from "dotenv";
import { ElevenLabsClient } from "@elevenlabs/elevenlabs-js";

const ici = path.dirname(fileURLToPath(import.meta.url));
const racine = path.resolve(ici, "..", "..");
for (const f of [path.join(ici, ".env.local"), path.join(racine, ".env.local")])
  if (fs.existsSync(f)) dotenv.config({ path: f, quiet: true });

const args = process.argv.slice(2);
const essai = args.includes("--essai");
const simuler = args.includes("--simuler");
const forcer = args.includes("--forcer");
const iIds = args.indexOf("--ids");
const ids = iIds >= 0 && args[iIds + 1] ? new Set(args[iIds + 1].split(",").map((s) => s.trim())) : null;

const option = (nom, defaut) => {
  const i = args.indexOf(nom);
  return i >= 0 && args[i + 1] ? args[i + 1] : defaut;
};
const cheminManifeste = path.resolve(ici, option("--manifeste", "repliques.json"));
const cheminEtat = path.resolve(ici, option("--etat", "etat.json"));
if (!fs.existsSync(cheminManifeste)) {
  console.error("repliques.json introuvable : ouvre le projet dans Unity (il l'ecrit au chargement) " +
    "ou menu Vulg'elec > Phase 1 > Voix d'Alex : exporter les repliques pour le script.");
  process.exit(1);
}
const { dossier, reglages, repliques, prefixe = "Alex_" } = JSON.parse(fs.readFileSync(cheminManifeste, "utf8"));
const etat = fs.existsSync(cheminEtat) ? JSON.parse(fs.readFileSync(cheminEtat, "utf8")) : {};
const dossierSortie = path.join(racine, dossier);

if (!reglages.voiceId) {
  console.error("Aucune voix choisie : renseigne le Voice ID dans Unity (Vulg'elec > Phase 1 > Voix d'Alex).");
  process.exit(1);
}

const fichierDe = (r) => path.join(dossierSortie, `${prefixe}${r.id}.mp3`);
let aFaire = repliques.filter((r) => !ids || ids.has(r.id));
if (essai) aFaire = aFaire.slice(0, 1);
else if (!forcer) aFaire = aFaire.filter((r) => etat[r.id] !== r.empreinte || !fs.existsSync(fichierDe(r)));

const credits = aFaire.reduce((n, r) => n + r.texte.length, 0);
console.log(`Voix ${reglages.voiceId}, modele ${reglages.modele}`);
console.log(`${repliques.length} repliques, ${aFaire.length} a generer (${credits} caracteres ~ credits).`);
if (simuler) {
  for (const r of aFaire) console.log(`  - ${r.id} : ${r.texte}`);
  process.exit(0);
}
if (aFaire.length === 0) {
  console.log("Tout est a jour.");
  process.exit(0);
}

const cle = process.env.ELEVENLABS_API_KEY?.trim();
if (!cle) {
  console.error("Cle absente : cree Tools/VoixAlex/.env.local avec la ligne ELEVENLABS_API_KEY=ta_cle");
  process.exit(1);
}
const client = new ElevenLabsClient({ apiKey: cle });

/** La reponse du SDK peut etre un ReadableStream, un iterable asynchrone ou deja des octets selon sa version. */
async function versBuffer(reponse) {
  if (reponse instanceof Uint8Array || reponse instanceof ArrayBuffer) return Buffer.from(reponse);
  if (reponse && typeof reponse.getReader === "function") {
    const morceaux = [];
    const lecteur = reponse.getReader();
    for (;;) {
      const { done, value } = await lecteur.read();
      if (done) break;
      morceaux.push(Buffer.from(value));
    }
    return Buffer.concat(morceaux);
  }
  if (reponse && typeof reponse[Symbol.asyncIterator] === "function") {
    const morceaux = [];
    for await (const m of reponse) morceaux.push(Buffer.from(m));
    return Buffer.concat(morceaux);
  }
  if (reponse && typeof reponse.arrayBuffer === "function") return Buffer.from(await reponse.arrayBuffer());
  return Buffer.from(reponse);
}

const attendre = (ms) => new Promise((ok) => setTimeout(ok, ms));

async function synthetiser(r) {
  for (let tentative = 1; ; tentative++) {
    try {
      const reponse = await client.textToSpeech.convert(r.voix || reglages.voiceId, {
        text: r.texte,
        modelId: reglages.modele,
        outputFormat: reglages.format || "mp3_44100_128",
        previousText: r.precedent,
        nextText: r.suivant,
        voiceSettings: {
          stability: reglages.stabilite,
          similarityBoost: reglages.similarite,
          style: reglages.style,
          speed: reglages.vitesse,
          useSpeakerBoost: true,
        },
      });
      const octets = await versBuffer(reponse);
      if (octets.length < 1000) throw new Error(`reponse trop courte (${octets.length} octets)`);
      return octets;
    } catch (e) {
      const code = e?.statusCode ?? e?.status;
      const detail = JSON.stringify(e?.body?.detail ?? e?.body ?? e?.message ?? e);
      if ((code === 429 || code >= 500) && tentative < 4) {
        console.warn(`  ${code}, nouvel essai dans ${tentative * 5} s...`);
        await attendre(tentative * 5000);
        continue;
      }
      if (code === 402) throw new Error(`402 : le forfait ne permet pas cette voix via l'API. ${detail}`);
      if (code === 401) throw new Error(`401 : cle refusee ou permission manquante (text_to_speech). ${detail}`);
      if (code === 422) throw new Error(`422 : requete refusee (modele ou reglage inconnu ?). ${detail}`);
      throw new Error(`${code ?? "erreur"} : ${detail}`);
    }
  }
}

fs.mkdirSync(dossierSortie, { recursive: true });
let faites = 0;
for (const r of aFaire) {
  process.stdout.write(`[${faites + 1}/${aFaire.length}] ${r.id} ... `);
  let octets;
  try {
    octets = await synthetiser(r);
  } catch (e) {
    console.log("ECHEC");
    console.error(e.message);
    console.error(`Arret : ${faites} voix generee(s). Relance la commande pour reprendre.`);
    process.exit(1);
  }
  if (essai) {
    const sortie = path.join(ici, "essai.mp3");
    fs.writeFileSync(sortie, octets);
    console.log(`ok -> ${sortie}`);
    process.exit(0);
  }
  fs.writeFileSync(fichierDe(r), octets);
  etat[r.id] = r.empreinte;
  // Ecrit a chaque replique : une interruption ne fait rien perdre.
  const trie = Object.fromEntries(Object.keys(etat).sort().map((k) => [k, etat[k]]));
  fs.writeFileSync(cheminEtat, JSON.stringify(trie, null, 2) + "\n");
  faites++;
  console.log(`ok (${Math.round(octets.length / 1024)} Ko)`);
}
console.log(`${faites} voix generee(s) dans ${dossier}. Reviens dans Unity : elles sont reliees automatiquement.`);
