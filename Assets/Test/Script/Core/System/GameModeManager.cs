
using UnityEngine;

public class GameModeManager : MonoBehaviour
{
    [Header("Movement References")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private HarvesterMovement harvesterMovement;

    [Header("UI References")]
    [SerializeField] private GameObject enterHarvesterButton;
    [SerializeField] private GameObject exitHarvesterButton;

    [Header("Camera References")]
    [SerializeField] private GameObject playerCamera;
    private bool playerInZone;

    public bool IsPlayerMode;

    private void Start()
    {
        SetPlayerMode();
    }

    public void SetPlayerMode()
    {
        IsPlayerMode = true;

        playerMovement.enabled = true;
        harvesterMovement.enabled = false;

        playerCamera.SetActive(true);

        UpdateButtons();
    }

    public void SetHarvesterMode()
    {
        IsPlayerMode = false;

        playerMovement.enabled = false;
        harvesterMovement.enabled = true;
    
        playerCamera.SetActive(false);

        UpdateButtons();
    }

    public void Interact()
    {
        if (IsPlayerMode && playerInZone)
        {
            SetHarvesterMode();
        }
        else if (!IsPlayerMode)
        {
            SetPlayerMode();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log($"Trigger entered by: {other.name}");
        if (BelongsTo(other.transform, playerMovement.transform))
        {
            playerInZone = true;
            Debug.Log("Player entered the harvester zone.");
            UpdateButtons();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (BelongsTo(other.transform, playerMovement.transform))
        {
            playerInZone = false;
            UpdateButtons();
        }
    }

    private bool BelongsTo(Transform target, Transform root)
    {
        return target == root || target.IsChildOf(root);
    }

    private void UpdateButtons()
    {
        if (enterHarvesterButton != null)
            enterHarvesterButton.SetActive(IsPlayerMode && playerInZone);

        if (exitHarvesterButton != null)
            exitHarvesterButton.SetActive(!IsPlayerMode);
    }
}
