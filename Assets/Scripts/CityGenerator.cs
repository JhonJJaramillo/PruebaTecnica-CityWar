using UnityEngine;

public enum BuildingTheme { GreenBlue, RedYellow, Mixed }

[ExecuteAlways]
public class CityGenerator : MonoBehaviour
{
    [Header("City Settings")]
    public int cityWidth = 15;
    public int cityHeight = 15;
    public int blockSize = 3;
    public float buildingSize = 1.0f;
    public float buildingSpacing = 0.1f;
    public float streetWidth = 2.0f;

    [Header("Appearance")]
    public int windowTileSize = 32;
    public FilterMode windowFilter = FilterMode.Point;
    public Material blockFoundationMaterial;
    
    [Header("Distribution")]
    [Tooltip("Controla la densidad de edificios. Más bajo = más huecos.")]
    [Range(0, 1)] public float buildingDensity = 0.7f;
    [Tooltip("Controla el tamaño de las zonas vacías. Más alto = zonas vacías más grandes.")]
    public float densityNoiseScale = 20f;
    [Tooltip("Mueve el mapa de distribución para encontrar un patrón que te guste.")]
    public Vector2 densityOffset;

    [Header("Building Height")]
    [Tooltip("Altura mínima que puede tener un edificio.")]
    public float minBuildingHeight = 4f;
    [Tooltip("Altura máxima que puede tener un edificio.")]
    public float maxBuildingHeight = 25f;
    [Tooltip("Controla el tamaño de los 'distritos' de edificios altos/bajos. Más alto = distritos más grandes.")]
    public float heightNoiseScale = 50f;
    [Tooltip("Mueve el mapa de alturas para cambiar la ubicación de los distritos.")]
    public Vector2 heightOffset;

    [Header("Effects")]
    [Tooltip("Arrastra aquí tu Prefab de partículas de fuego.")]
    public GameObject fireParticlePrefab;
    [Tooltip("Probabilidad (de 0 a 1) de que un edificio tenga fuego.")]
    [Range(0, 1)] public float fireChance = 0.2f;
    [Tooltip("Arrastra aquí tu Prefab para las luces de las intersecciones.")]
    public GameObject intersectionLightPrefab;

    [Header("Runtime")]
    public bool generateOnStart = true;

    // internal
    GameObject cityRoot;
    Material streetMaterial;

    void Start()
    {
        if (generateOnStart && Application.isPlaying)
            GenerateCity();
    }

    [ContextMenu("Generate City")]
    public void GenerateCity()
    {
        ClearCity();
        CreateStreetMaterial();

        float singleBuildingStep = buildingSize + buildingSpacing;
        float blockWidth = blockSize * buildingSize + (blockSize - 1) * buildingSpacing;
        float totalWidth = cityWidth * blockWidth + (cityWidth - 1) * streetWidth;
        float totalDepth = cityHeight * blockWidth + (cityHeight - 1) * streetWidth;
        
        cityRoot = new GameObject("CityRoot");
        cityRoot.transform.SetParent(this.transform, false);

        GameObject streetPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        streetPlane.name = "Street Asphault";
        streetPlane.transform.SetParent(cityRoot.transform, false);
        streetPlane.transform.position = new Vector3(0, -0.02f, 0);
        streetPlane.transform.localScale = new Vector3(totalWidth / 10f, 1, totalDepth / 10f);
        streetPlane.GetComponent<Renderer>().sharedMaterial = streetMaterial;
        DestroyImmediate(streetPlane.GetComponent<Collider>());
        
        Vector3 origin = new Vector3(-totalWidth / 2.0f, 0, -totalDepth / 2.0f);

        for (int bx = 0; bx < cityWidth; bx++)
        {
            for (int bz = 0; bz < cityHeight; bz++)
            {
                GenerateBlock(bx, bz, origin, blockWidth, singleBuildingStep);
            }
        }
        
        GenerateIntersectionLights(origin, blockWidth);
    }

    void ClearCity()
    {
        Transform existing = transform.Find("CityRoot");
        if (existing != null)
            DestroyImmediate(existing.gameObject);
    }

    void GenerateBlock(int bx, int bz, Vector3 origin, float blockWidth, float singleStep)
    {
        BuildingTheme theme = (BuildingTheme)Random.Range(0, 3);

        float blockStartX = origin.x + bx * (blockWidth + streetWidth);
        float blockStartZ = origin.z + bz * (blockWidth + streetWidth);

        GameObject foundation = GameObject.CreatePrimitive(PrimitiveType.Cube);
        foundation.name = $"Foundation_{bx}_{bz}";
        foundation.transform.SetParent(cityRoot.transform, false);
        foundation.transform.position = new Vector3(blockStartX + blockWidth / 2f, -0.01f, blockStartZ + blockWidth / 2f);
        foundation.transform.localScale = new Vector3(blockWidth, 0.01f, blockWidth);
        foundation.GetComponent<Renderer>().sharedMaterial = blockFoundationMaterial;
        DestroyImmediate(foundation.GetComponent<Collider>());
        
        for (int x = 0; x < blockSize; x++)
        {
            for (int z = 0; z < blockSize; z++)
            {
                float px = blockStartX + x * singleStep + buildingSize / 2.0f;
                float pz = blockStartZ + z * singleStep + buildingSize / 2.0f;

                float densityNoiseValue = Mathf.PerlinNoise((px + densityOffset.x) / densityNoiseScale, (pz + densityOffset.y) / densityNoiseScale);

                if (densityNoiseValue < buildingDensity)
                {
                    float heightNoiseValue = Mathf.PerlinNoise((px + heightOffset.x) / heightNoiseScale, (pz + heightOffset.y) / heightNoiseScale);
                    float height = Mathf.Lerp(minBuildingHeight, maxBuildingHeight, heightNoiseValue);

                    GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.transform.SetParent(cityRoot.transform, false);
                    b.name = $"B_{bx}_{bz}_{x}_{z}";
                    b.transform.position = new Vector3(px, height / 2.0f, pz);
                    b.transform.localScale = new Vector3(buildingSize, height, buildingSize);

                    var rend = b.GetComponent<Renderer>();
                    rend.material = CreateWindowMaterial(theme);

                    AdjustCubeUVsForTiling(b, height);
                    DestroyImmediate(b.GetComponent<Collider>());
                    
                    if (fireParticlePrefab != null && Random.value < fireChance)
                    {
                        Vector3 firePosition = new Vector3(px, height, pz);
                        Instantiate(fireParticlePrefab, firePosition, Quaternion.identity, b.transform);
                    }
                }
            }
        }
    }

    Material CreateWindowMaterial(BuildingTheme theme)
    {
        int tile = windowTileSize;
        Texture2D tex = new Texture2D(tile, tile, TextureFormat.RGBA32, false);
        tex.filterMode = windowFilter;
        Color facadeColor = new Color(0.02f, 0.02f, 0.04f);
        
        Color[] windowColors;

        if (theme == BuildingTheme.GreenBlue)
        {
            windowColors = new Color[] { new Color(0.1f, 0.8f, 0.4f), new Color(0.0f, 1.0f, 1.0f), new Color(0.2f, 0.6f, 0.8f) };
        }
        else if (theme == BuildingTheme.RedYellow)
        {
            windowColors = new Color[] { new Color(0.9f, 0.3f, 0.2f), new Color(1.0f, 1.0f, 0.0f), new Color(1.0f, 0.5f, 0.0f) };
        }
        else // Mixed
        {
            windowColors = new Color[] { new Color(0.1f, 0.8f, 0.4f), new Color(0.9f, 0.3f, 0.2f), new Color(1.0f, 1.0f, 0.0f), new Color(0.0f, 1.0f, 1.0f) };
        }

        Color dimWindowColor = new Color(0.2f, 0.2f, 0.3f, 1.0f);

        for (int y = 0; y < tile; y++) for (int x = 0; x < tile; x++) tex.SetPixel(x, y, facadeColor);
        int windowCount = 7; int windowWidth = 2; int windowHeight = 2; int verticalSpacing = 2;
        int horizontalGap = (tile - (windowCount * windowWidth)) / (windowCount + 1);
        int terraceHeightInPixels = 4;

        for (int y = horizontalGap; y < tile - terraceHeightInPixels; y += windowHeight + verticalSpacing){
            for (int i = 0; i < windowCount; i++){
                int x = horizontalGap + i * (windowWidth + horizontalGap);
                if (Random.value < 0.85f){
                    Color finalColor = Random.value < 0.2f ? dimWindowColor : windowColors[Random.Range(0, windowColors.Length)];
                    for (int wy = 0; wy < windowHeight; wy++) for (int wx = 0; wx < windowWidth; wx++) tex.SetPixel(x + wx, y + wy, finalColor);
                }
            }
        }
        tex.Apply(); tex.wrapMode = TextureWrapMode.Repeat;
        Material mat = new Material(Shader.Find("Standard"));
        mat.color = facadeColor; mat.SetFloat("_Metallic", 0.1f); mat.SetFloat("_Glossiness", 0.4f);
        mat.SetTexture("_MainTex", tex); mat.EnableKeyword("_EMISSION"); mat.SetTexture("_EmissionMap", tex);
        mat.SetColor("_EmissionColor", Color.white * 2.0f);
        return mat;
    }

    void AdjustCubeUVsForTiling(GameObject cube, float height)
    {
        Mesh mesh = cube.GetComponent<MeshFilter>().mesh;
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        Vector2[] uvs = new Vector2[vertices.Length];
        float tiling = Mathf.Round(height);
        for (int i = 0; i < uvs.Length; i++){
            float u_coord, v_coord;
            v_coord = (vertices[i].y + 0.5f) * tiling;
            if (Mathf.Abs(normals[i].x) > 0.5f) { u_coord = vertices[i].z + 0.5f; }
            else { u_coord = vertices[i].x + 0.5f; }
            uvs[i] = new Vector2(u_coord, v_coord);
        }
        mesh.uv = uvs;
    }

    void GenerateIntersectionLights(Vector3 origin, float blockWidth)
    {
        if (intersectionLightPrefab == null) return;

        GameObject lightRoot = new GameObject("IntersectionLights");
        lightRoot.transform.SetParent(cityRoot.transform, false);

        for (int bx = 0; bx < cityWidth - 1; bx++)
        {
            for (int bz = 0; bz < cityHeight - 1; bz++)
            {
                float xPos = origin.x + (bx * (blockWidth + streetWidth)) + blockWidth + (streetWidth / 2.0f);
                float zPos = origin.z + (bz * (blockWidth + streetWidth)) + blockWidth + (streetWidth / 2.0f);
                Vector3 lightPosition = new Vector3(xPos, 0.1f, zPos);
                Instantiate(intersectionLightPrefab, lightPosition, Quaternion.identity, lightRoot.transform);
            }
        }
    }
    
    void CreateStreetMaterial()
    {
        Texture2D streetTexture = CreateRoadTexture();
        streetMaterial = new Material(Shader.Find("Standard"));
        streetMaterial.color = Color.black;
        streetMaterial.EnableKeyword("_EMISSION");
        streetMaterial.mainTexture = streetTexture;
        streetMaterial.SetTexture("_EmissionMap", streetTexture);
        streetMaterial.SetColor("_EmissionColor", Color.white * 1.5f);
        
        streetMaterial.mainTextureScale = new Vector2(cityWidth, cityHeight);
    }
    
    // --- FUNCIÓN DE TEXTURA DE CALLES - VERSIÓN FINAL CORREGIDA (SOLO 2 LÍNEAS) ---
    Texture2D CreateRoadTexture()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;

        Color asphalt = Color.black;
        Color yellowIntersection = new Color(1f, 0.7f, 0f, 1f);
        Color whiteLane = Color.white;
        
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = asphalt;

        int streetMargin = size / 4; 

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Define las áreas
                int intersectionSize = streetMargin;
                bool inIntersection = (x < intersectionSize && y < intersectionSize) || 
                                      (x > size - intersectionSize -1 && y < intersectionSize) ||
                                      (x < intersectionSize && y > size - intersectionSize -1) ||
                                      (x > size - intersectionSize -1 && y > size - intersectionSize -1);

                bool inVerticalStrip = x < streetMargin || x > size - streetMargin - 1;
                bool inHorizontalStrip = y < streetMargin || y > size - streetMargin - 1;

                if (inIntersection)
                {
                    int gridSize = 4;
                    if (x % gridSize < 2 || y % gridSize < 2)
                    {
                        pixels[y * size + x] = yellowIntersection;
                    }
                }
                // Dibuja las líneas verticales SOLO si no es una intersección
                else if (inVerticalStrip)
                {
                    int lineThickness = 1;
                    int dashLength = 12;
                    int dashGap = 8;
                    int lineOffset = 4;
                    
                    int roadCenter = (x < streetMargin) ? streetMargin / 4 : size - (streetMargin / 4);
                    if (Mathf.Abs(x - (roadCenter - lineOffset)) < lineThickness || Mathf.Abs(x - (roadCenter + lineOffset)) < lineThickness)
                    {
                        if (y % (dashLength + dashGap) < dashLength) pixels[y * size + x] = whiteLane;
                    }
                }
                // Dibuja las líneas horizontales SOLO si no es una intersección ni una calle vertical
                else if (inHorizontalStrip)
                {
                    int lineThickness = 1;
                    int dashLength = 12;
                    int dashGap = 8;
                    int lineOffset = 4;

                    int roadCenter = (y < streetMargin) ? streetMargin / 4 : size - (streetMargin / 4);
                    if (Mathf.Abs(y - (roadCenter - lineOffset)) < lineThickness || Mathf.Abs(y - (roadCenter + lineOffset)) < lineThickness)
                    {
                        if (x % (dashLength + dashGap) < dashLength) pixels[y * size + x] = whiteLane;
                    }
                }
            }
        }
        
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }
}





