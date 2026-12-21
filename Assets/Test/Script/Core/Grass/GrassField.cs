
using UnityEngine;

public class GrassField : MonoBehaviour
{
    [Header("Grass Prefab")]
    [SerializeField] private GrassCell grassPrefab;

    [Header("Grid Settings")]
    [SerializeField] private int columns = 40;
    [SerializeField] private int rows = 96;
    [SerializeField] private float cellSize = 0.3f;

    [Header("Field Position")]
    [SerializeField] private float startX = -6f;
    [SerializeField] private float startZ = 0f;

    private GrassCell[,] grassCells;

    private void Start()
    {
        GenerateField();
    }

    private void GenerateField()
    {
        grassCells = new GrassCell[columns, rows];

        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                Vector3 position = new Vector3(
                    startX + (x + 0.5f) * cellSize,
                    0f,
                    startZ + (z + 0.5f) * cellSize
                );

                GrassCell grass = Instantiate(
                    grassPrefab,
                    position,
                    Quaternion.identity,
                    transform
                );

                grass.name = $"Grass_{x}_{z}";

                grassCells[x, z] = grass;
            }
        }
    }

    public bool CutAt(Vector3 worldPosition, float radius)
    {
        if (grassCells == null)
            return false;

        bool cutSomething = false;

        int minX = Mathf.Max(
            0,
            Mathf.FloorToInt((worldPosition.x - radius - startX) / cellSize)
        );

        int maxX = Mathf.Min(
            columns - 1,
            Mathf.FloorToInt((worldPosition.x + radius - startX) / cellSize)
        );

        int minZ = Mathf.Max(
            0,
            Mathf.FloorToInt((worldPosition.z - radius - startZ) / cellSize)
        );

        int maxZ = Mathf.Min(
            rows - 1,
            Mathf.FloorToInt((worldPosition.z + radius - startZ) / cellSize)
        );

        float radiusSqr = radius * radius;

        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                GrassCell grass = grassCells[x, z];

                if (grass == null || grass.IsCut)
                    continue;

                Vector3 difference =
                    grass.transform.position - worldPosition;

                difference.y = 0f;

                if (difference.sqrMagnitude <= radiusSqr)
                {
                    grass.Cut();
                    cutSomething = true;
                }
            }
        }

        return cutSomething;
    }
}
