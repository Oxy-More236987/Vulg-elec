using GogoGaga.OptimizedRopesAndCables;
using TMPro;
using UnityEngine;

/// <summary>
/// Retour visuel de la prise d'arrivée : voyant et texte selon que l'extrémité
/// du câble (RopeEndSnap) est raccordée ou non, avec le type de câble choisi.
/// </summary>
public class CableConnectionFeedback : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] private RopeEndSnap cableEnd;
    [SerializeField] private CableSelector selector;
    [SerializeField] private Renderer indicator;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private Color waitingColor = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] private Color connectedColor = new Color(0.2f, 0.8f, 0.25f);

    private MaterialPropertyBlock block;
    private bool shownConnected;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (selector != null)
            selector.SelectedTypeChanged += OnTypeChanged;
    }

    private void OnDisable()
    {
        if (selector != null)
            selector.SelectedTypeChanged -= OnTypeChanged;
    }

    private void Start()
    {
        Refresh(cableEnd != null && cableEnd.IsSnapped);
    }

    private void Update()
    {
        bool connected = cableEnd != null && cableEnd.IsSnapped;

        if (connected != shownConnected)
            Refresh(connected);
    }

    private void OnTypeChanged(CableType type)
    {
        Refresh(shownConnected);
    }

    private void Refresh(bool connected)
    {
        shownConnected = connected;

        if (indicator != null)
        {
            indicator.GetPropertyBlock(block);
            block.SetColor(BaseColorId, connected ? connectedColor : waitingColor);
            indicator.SetPropertyBlock(block);
        }

        if (statusLabel == null)
            return;

        if (!connected)
        {
            statusLabel.text = "Prise d'arrivée\nAmène le bout du câble ici";
            return;
        }

        string typeName = selector != null && selector.SelectedType != null
            ? selector.SelectedType.displayName
            : "";

        statusLabel.text = "Raccordé !\n" + typeName;
    }
}
