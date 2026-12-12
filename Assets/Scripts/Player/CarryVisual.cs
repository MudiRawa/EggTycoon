
using System.Collections.Generic;
using UnityEngine;

public class CarryVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform stackPoint;
    [SerializeField] private GameObject cornPrefab;

    [Header("Stack Position")]
    [SerializeField] private float verticalSpacing = 0.12f;
    [SerializeField] private Vector3 localRotation = new Vector3(90f, 0f, 0f);
    [SerializeField] private Vector3 localScale = Vector3.one;

    private CarrySystem carry;
    private readonly List<GameObject> visuals = new List<GameObject>();

    private void Start()
    {
        carry = GetComponent<CarrySystem>();

        if (carry == null)
        {
            Debug.LogError("CarrySystem tidak ditemukan!");
            return;
        }

        carry.Changed += UpdateVisual;
        UpdateVisual();
    }

    private void OnDestroy()
    {
        if (carry != null)
            carry.Changed -= UpdateVisual;
    }

    private void UpdateVisual()
    {
        if (carry == null || cornPrefab == null || stackPoint == null)
            return;

        // Kurangi visual jika jumlah barang berkurang
        while (visuals.Count > carry.Count)
        {
            int lastIndex = visuals.Count - 1;
            Destroy(visuals[lastIndex]);
            visuals.RemoveAt(lastIndex);
        }

        // Tambahkan visual jika jumlah barang bertambah
        while (visuals.Count < carry.Count)
        {
            int index = visuals.Count;

            GameObject corn = Instantiate(cornPrefab, stackPoint);
            corn.name = "CarriedCorn_" + index;

            corn.transform.localPosition = new Vector3(
                0f,
                index * verticalSpacing,
                0f
            );

            corn.transform.localRotation = Quaternion.Euler(localRotation);
            corn.transform.localScale = localScale;

            visuals.Add(corn);
        }
    }
}
