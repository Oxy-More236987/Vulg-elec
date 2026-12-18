using UnityEngine;

/// <summary>
/// Place sur "Maquette_Collider_Precis" : si le Mesh Collider n'a pas de maillage,
/// prend celui du terrain "Maquette" (enfant frere sous Maquette_Root) pour que le collider
/// epouse exactement le terrain visible.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshCollider))]
public class MaquetteColliderAuto : MonoBehaviour
{
    public string sourceName = "Maquette";

    void OnEnable() { Apply(); }

    [ContextMenu("Appliquer le maillage du terrain")]
    public void Apply()
    {
        var mc = GetComponent<MeshCollider>();
        if (mc == null || transform.parent == null) return;
        var src = transform.parent.Find(sourceName);
        if (src == null) return;
        var mf = src.GetComponentInChildren<MeshFilter>(true);
        if (mf == null || mf.sharedMesh == null) return;
        if (mc.sharedMesh != mf.sharedMesh) mc.sharedMesh = mf.sharedMesh;
    }
}
