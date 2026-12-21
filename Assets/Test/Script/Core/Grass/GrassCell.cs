using UnityEngine;

public class GrassCell : MonoBehaviour
{
    [SerializeField] private GameObject uncutGrass;
    [SerializeField] private GameObject cutGrass;

    public bool IsCut { get; private set; }

    private void Awake()
    {
        SetCutState(false);
    }

    public void Cut()
    {
        if (IsCut)
            return;

        SetCutState(true);
    }

    private void SetCutState(bool cut)
    {
        IsCut = cut;

        if (uncutGrass != null)
            uncutGrass.SetActive(!cut);

        if (cutGrass != null)
            cutGrass.SetActive(cut);
    }
}