using UnityEngine;
using UnityEditor;
using TMPro;

[CustomEditor(typeof(AssetZooOrganizer))]
public class AssetZooEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        AssetZooOrganizer organizer = (AssetZooOrganizer)target;

        GUILayout.Space(10);

        if (organizer.zones == null)
            return;

        // Individual zone update buttons
        foreach (ZooZone zone in organizer.zones)
        {
            if (zone == null)
                continue;

            if (GUILayout.Button("Update " + zone.zoneName))
            {
                UpdateZone(organizer, zone);
            }
        }

        GUILayout.Space(10);

        // Update every zone, then organize the entire zoo
        if (GUILayout.Button("UPDATE ALL ZONES"))
        {
            foreach (ZooZone zone in organizer.zones)
            {
                if (zone == null)
                    continue;

                UpdateZone(organizer, zone);
            }

            LayoutZones(organizer);
            CreateMasterFloor(organizer);
        }
    }

    private void UpdateZone(AssetZooOrganizer organizer, ZooZone zone)
    {
        Transform existingZone = organizer.transform.Find(zone.zoneName);

        // Create the zone if it does not already exist
        if (existingZone == null)
        {
            GameObject zoneObject = new GameObject(zone.zoneName);
            zoneObject.transform.SetParent(organizer.transform);

            existingZone = zoneObject.transform;
        }

        // Clear previously generated objects from the zone
        while (existingZone.childCount > 0)
        {
            DestroyImmediate(existingZone.GetChild(0).gameObject);
        }

        // Spawn the current assets
        if (zone.assets != null)
        {
            int index = 0;
            float currentX = 0f;
            float currentZ = 0f;
            float rowDepth = 0f;

            Bounds zoneBounds = new Bounds();
            bool hasBounds = false;

            foreach (GameObject asset in zone.assets)
            {
                if (asset == null)
                    continue;

                float prefabY = asset.transform.localPosition.y;

                GameObject instance =
                    PrefabUtility.InstantiatePrefab(asset) as GameObject;

                if (instance == null)
                {
                    Debug.LogError("Could not instantiate: " + asset.name);
                    continue;
                }

                instance.transform.SetParent(existingZone);

                // Measure asset
                Bounds bounds = GetObjectBounds(instance);

                float objectWidth = bounds.size.x;
                float objectDepth = bounds.size.z;

                // Position asset
                instance.transform.localPosition = new Vector3(
                    currentX + objectWidth / 2f,
                    prefabY,
                    currentZ
                );

                // Measure again after positioning
                Bounds placedBounds = GetObjectBounds(instance);

                if (!hasBounds)
                {
                    zoneBounds = placedBounds;
                    hasBounds = true;
                }
                else
                {
                    zoneBounds.Encapsulate(placedBounds);
                }

                currentX += objectWidth + zone.spacing;

                rowDepth = Mathf.Max(rowDepth, objectDepth);

                index++;

                // Start new row
                if (zone.objectsPerRow > 0 &&
                    index % zone.objectsPerRow == 0)
                {
                    currentX = 0f;
                    currentZ += rowDepth + zone.spacing;
                    rowDepth = 0f;
                }
            }

            if (hasBounds)
            {
                CreateZonePlatform(existingZone, zone, zoneBounds);
                CreateZoneLabel(existingZone, zone, zoneBounds);
            }
        }
    }

    private void CreateZonePlatform(
        Transform existingZone,
        ZooZone zone,
        Bounds zoneBounds)
    {
        GameObject platform =
            GameObject.CreatePrimitive(PrimitiveType.Cube);

        platform.name = "Zone Platform";
        platform.transform.SetParent(existingZone);

        float padding = 1f;
        float thickness = 0.1f;

        platform.transform.position = new Vector3(
            zoneBounds.center.x,
            -0.1f,
            zoneBounds.center.z
        );

        platform.transform.localScale = new Vector3(
            zoneBounds.size.x + padding * 2f,
            thickness,
            zoneBounds.size.z + padding * 2f
        );

        ApplyPlatformMaterial(
            platform,
            zone.platformMaterial,
            zone.platformColor,
            zone.textureTileSize
        );
    }

    private void CreateZoneLabel(
        Transform existingZone,
        ZooZone zone,
        Bounds zoneBounds)
    {
        GameObject labelObject = new GameObject("Zone Label");
        labelObject.transform.SetParent(existingZone);

        TextMeshPro label = labelObject.AddComponent<TextMeshPro>();

        label.text = zone.zoneName;
        label.fontSize = 2f;
        label.alignment = TextAlignmentOptions.Center;

        // Position label near the front of the zone
        labelObject.transform.position = new Vector3(
            zoneBounds.center.x,
            -0.1f,
            zoneBounds.max.z + 1.2f
        );

        // Lay text flat so it can be read from above
        labelObject.transform.rotation =
            Quaternion.Euler(90f, 180f, 0f);
    }

    private void LayoutZones(AssetZooOrganizer organizer)
    {
        float zoneSpacing = 4f;
        float currentX = 0f;

        foreach (ZooZone zone in organizer.zones)
        {
            if (zone == null)
                continue;

            Transform zoneTransform =
                organizer.transform.Find(zone.zoneName);

            if (zoneTransform == null)
                continue;

            Renderer platformRenderer =
                GetZonePlatformRenderer(zoneTransform);

            if (platformRenderer == null)
                continue;

            // Find platform width before moving the zone
            float zoneWidth = platformRenderer.bounds.size.x;

            zoneTransform.position = new Vector3(
                currentX,
                0f,
                0f
            );

            currentX += zoneWidth + zoneSpacing;
        }
    }

    private Renderer GetZonePlatformRenderer(Transform zone)
    {
        Transform platform = zone.Find("Zone Platform");

        if (platform == null)
            return null;

        return platform.GetComponent<Renderer>();
    }

    private void CreateMasterFloor(AssetZooOrganizer organizer)
    {
        // Delete old master floor
        Transform oldFloor =
            organizer.transform.Find("Master Zoo Floor");

        if (oldFloor != null)
        {
            DestroyImmediate(oldFloor.gameObject);
        }

        Bounds zooBounds = new Bounds();
        bool hasBounds = false;


        foreach (ZooZone zone in organizer.zones)
        {
            if (zone == null)
                continue;

            Transform zoneTransform =
                organizer.transform.Find(zone.zoneName);

            if (zoneTransform == null)
                continue;

            Renderer platformRenderer =
                GetZonePlatformRenderer(zoneTransform);

            if (platformRenderer == null)
                continue;

            if (!hasBounds)
            {
                zooBounds = platformRenderer.bounds;
                hasBounds = true;
            }
            else
            {
                zooBounds.Encapsulate(platformRenderer.bounds);
            }
        }

        if (!hasBounds)
            return;

        GameObject floor =
            GameObject.CreatePrimitive(PrimitiveType.Cube);

        floor.name = "Master Zoo Floor";
        floor.transform.SetParent(organizer.transform);

        float padding = 2f;
        float paddingMultiplier = 2f;
        float thickness = 0.1f;

        // Find whichever side of the zoo is larger
        float largestSide = Mathf.Max(
            zooBounds.size.x,
            zooBounds.size.z
        );

        // Add extra walking room around the entire zoo
        float finalPadding = padding * paddingMultiplier;

        // Make both X and Z use the same size
        float floorSize = largestSide + finalPadding * 2f;

        floor.transform.position = new Vector3(
            zooBounds.center.x,
            -0.2f,
            zooBounds.center.z
        );

        floor.transform.localScale = new Vector3(
            floorSize,
            thickness,
            floorSize
        );

        ApplyPlatformMaterial(
            floor,
            organizer.masterFloorMaterial,
            organizer.masterFloorColor,
            organizer.masterFloorTileSize
        );
    }

    private void ApplyPlatformMaterial(
        GameObject platform,
        Material sourceMaterial,
        Color color,
        float tileSize)
    {
        Renderer platformRenderer =
            platform.GetComponent<Renderer>();

        if (sourceMaterial == null)
            return;

        Material materialInstance =
            new Material(sourceMaterial);

        materialInstance.color = color;

        float platformWidth =
            platform.transform.localScale.x;

        float platformDepth =
            platform.transform.localScale.z;

        // Prevent divide by zero
        if (tileSize <= 0f)
            tileSize = 1f;

        materialInstance.mainTextureScale = new Vector2(
            platformWidth / tileSize,
            platformDepth / tileSize
        );

        platformRenderer.sharedMaterial = materialInstance;
    }

    private Bounds GetObjectBounds(GameObject obj)
    {
        Renderer[] renderers =
            obj.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Bounds(
                obj.transform.position,
                Vector3.one
            );
        }

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }
}