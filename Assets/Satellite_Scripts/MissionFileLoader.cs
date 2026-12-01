using UnityEngine;

[DefaultExecutionOrder(-1000)]
public class MissionFileLoader : MonoBehaviour
{
    public SatelliteDataManager dataManager;

    [Header("Runtime Diagnostics")]
    public string loadedMissionFile;
    public bool menuSelectionApplied;

    void Awake()
    {
        if (dataManager == null)
        {
            dataManager =
                GetComponent<SatelliteDataManager>();
        }

        if (dataManager == null)
        {
            Debug.LogError(
                "MissionFileLoader: Data Manager missing."
            );

            return;
        }

        string selectedFile =
            MainMenuController.SelectedMissionFile;

        if (string.IsNullOrWhiteSpace(selectedFile))
        {
            loadedMissionFile = dataManager.fileName;

            menuSelectionApplied = false;

            return;
        }

        dataManager.inputMode =
            SatelliteDataManager.InputMode.FilePlayback;

        dataManager.fileName = selectedFile;

        loadedMissionFile = selectedFile;
        menuSelectionApplied = true;

        Debug.Log(
            "Mission file loaded from main menu: " +
            loadedMissionFile
        );
    }
}