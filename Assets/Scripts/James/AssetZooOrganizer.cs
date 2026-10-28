using UnityEngine;

[System.Serializable]
public class ZooZone
{
    public string zoneName;
    public GameObject[] assets;
    public float spacing = 2f;
    public int objectsPerRow = 5;

    public Material platformMaterial;
    public Color platformColor = Color.white;
    public float textureTileSize = 1f;
}

public class AssetZooOrganizer : MonoBehaviour
{
    public ZooZone[] zones;

    [Header("Master Floor Settings")]
    public Material masterFloorMaterial;
    public Color masterFloorColor = Color.white;
    public float masterFloorTileSize = 1f;
}