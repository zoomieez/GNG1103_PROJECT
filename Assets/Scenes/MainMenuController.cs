using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using TMPro;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

public class MainMenuController : MonoBehaviour
{
    [Header("VR Menu Settings")]
    public bool showDesktopUI = false;
    public bool enableVRControls = true;
    public bool swapControllers = true;

    public GameObject instructionsPanel;
    public TMP_Text missionFileText;

    private bool previousX;
    private bool previousY;
    private bool previousA;
    private bool previousB;
    private bool fileJoystickLocked = false;

    [Header("Scene Settings")]
    public string simulationSceneName = "SampleScene";

    [Header("Mission File Settings")]
    public string defaultFile = "sample_vr_frames.ndjson";
    public float panelWidth = 550f;
    public float panelHeight = 155f;
    public float margin = 25f;

    public static string SelectedMissionFile
    {
        get;
        private set;
    }

    [Header("Runtime Diagnostics")]
    public string selectedFile;
    public string selectedFilePath;
    public string fileStatus;
    public bool fileReady;
    public int availableFileCount;
    public int importedFileCount;
    public string importedFilesDirectory;

    private string[] missionFiles = new string[0];
    private int selectedIndex;

    private GUIStyle titleStyle;
    private GUIStyle fileStyle;
    private GUIStyle statusStyle;
    private GUIStyle buttonStyle;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSelection()
    {
        SelectedMissionFile = null;
    }

    void Start()
    {
        importedFilesDirectory = Path.Combine(
            Application.persistentDataPath,
            "MissionFiles"
        );

        selectedFile = defaultFile;

        if (instructionsPanel != null)
            instructionsPanel.SetActive(false);

        RefreshFiles();
        UpdateMissionFileText();
    }

    void Update()
    {
        UpdateMissionFileText();

        if (!enableVRControls)
            return;

        InputDevice right = InputDevices.GetDeviceAtXRNode(
            XRNode.RightHand
        );

        bool a = false;
        bool b = false;
        Vector2 joystick = Vector2.zero;

        right.TryGetFeatureValue(
            CommonUsages.primaryButton, out a);

        right.TryGetFeatureValue(
            CommonUsages.secondaryButton, out b);

        right.TryGetFeatureValue(
            CommonUsages.primary2DAxis, out joystick);

        bool aPressed = a && !previousA;
        bool bPressed = b && !previousB;

        previousA = a;
        previousB = b;

        if (bPressed)
        {
            ToggleInstructions();
            return;
        }

        if (instructionsPanel != null &&
            instructionsPanel.activeSelf)
            return;

        if (Mathf.Abs(joystick.x) < 0.25f)
            fileJoystickLocked = false;

        if (!fileJoystickLocked)
        {
            if (joystick.x > 0.65f)
            {
                NextFile();
                fileJoystickLocked = true;
            }
            else if (joystick.x < -0.65f)
            {
                PreviousFile();
                fileJoystickLocked = true;
            }
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow))
            PreviousFile();

        if (Input.GetKeyDown(KeyCode.RightArrow))
            NextFile();

        if (Input.GetKeyDown(KeyCode.F))
            BrowseMissionFile();

        if (Input.GetKeyDown(KeyCode.R))
            RefreshFiles();

        if (aPressed)
            StartSimulation();
    }

    // ==========================================
    // INSTRUCTIONS
    // ==========================================

    public void ToggleInstructions()
    {
        if (instructionsPanel == null)
            return;

        instructionsPanel.SetActive(
            !instructionsPanel.activeSelf
        );
    }

    public void OpenInstructions()
    {
        if (instructionsPanel != null)
            instructionsPanel.SetActive(true);
    }

    public void CloseInstructions()
    {
        if (instructionsPanel != null)
            instructionsPanel.SetActive(false);
    }

    // ==========================================
    // VR MISSION FILE DISPLAY
    // ==========================================

    void UpdateMissionFileText()
    {
        if (missionFileText == null)
            return;

        bool instructionsOpen =
            instructionsPanel != null &&
            instructionsPanel.activeSelf;

        missionFileText.gameObject.SetActive(
            !instructionsOpen
        );

        string counter = missionFiles.Length > 0
            ? "File " + (selectedIndex + 1) +
              " of " + missionFiles.Length
            : "0 files available";

        string fileName =
            string.IsNullOrEmpty(selectedFile)
                ? "No file selected"
                : selectedFile;

        string statusColor = fileReady
            ? "#8CFFB3"
            : "#FF6666";

        missionFileText.text =
            "<color=#79BFFF><b>MISSION TELEMETRY FILE</b></color>\n\n" +
            fileName + "\n" +
            "<color=" + statusColor + ">" +
            fileStatus + "</color>\n" +
            counter + "\n\n" +
            "<color=#B8CDE0>Right joystick: Change file\n" +
            "A: Start | B: Instructions</color>";

        missionFileText.color = Color.white;
    }

    // ==========================================
    // FILE DISCOVERY
    // ==========================================

    public void RefreshFiles()
    {
        string previousPath = selectedFilePath;

        try
        {
            List<string> files = new List<string>();

            string streamingFolder =
                Application.streamingAssetsPath;

            if (Directory.Exists(streamingFolder))
            {
                files.AddRange(
                    FindMissionFiles(streamingFolder)
                );
            }

            Directory.CreateDirectory(
                importedFilesDirectory
            );

            string[] importedFiles =
                FindMissionFiles(importedFilesDirectory);

            importedFileCount = importedFiles.Length;

            files.AddRange(importedFiles);

            missionFiles = files
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => Path.GetFileName(path))
                .ToArray();

            availableFileCount = missionFiles.Length;

            if (missionFiles.Length == 0)
            {
                selectedFile = "";
                selectedFilePath = "";
                fileReady = false;
                fileStatus = "No NDJSON files found";

                return;
            }

            selectedIndex = Array.FindIndex(
                missionFiles,
                path => string.Equals(
                    path,
                    previousPath,
                    StringComparison.OrdinalIgnoreCase
                )
            );

            if (selectedIndex < 0)
            {
                string defaultPath = Path.Combine(
                    streamingFolder,
                    defaultFile
                );

                selectedIndex = Array.FindIndex(
                    missionFiles,
                    path => string.Equals(
                        path,
                        defaultPath,
                        StringComparison.OrdinalIgnoreCase
                    )
                );
            }

            if (selectedIndex < 0)
                selectedIndex = 0;

            UpdateSelection();
        }
        catch (Exception e)
        {
            fileReady = false;
            fileStatus = "Unable to access mission files";

            Debug.LogWarning(e.Message);
        }
    }

    string[] FindMissionFiles(string directory)
    {
        return Directory
            .GetFiles(directory)
            .Where(path =>
                string.Equals(
                    Path.GetExtension(path),
                    ".ndjson",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .ToArray();
    }

    // ==========================================
    // FILE SELECTION
    // ==========================================

    public void PreviousFile()
    {
        if (missionFiles.Length == 0)
            return;

        selectedIndex =
            (selectedIndex - 1 + missionFiles.Length)
            % missionFiles.Length;

        UpdateSelection();
    }

    public void NextFile()
    {
        if (missionFiles.Length == 0)
            return;

        selectedIndex =
            (selectedIndex + 1)
            % missionFiles.Length;

        UpdateSelection();
    }

    void UpdateSelection()
    {
        selectedFilePath = missionFiles[selectedIndex];

        selectedFile = Path.GetFileName(
            selectedFilePath
        );

        ValidateSelectedFile();
        UpdateMissionFileText();
    }

    // ==========================================
    // EXTERNAL FILE IMPORTING
    // ==========================================

    public void BrowseMissionFile()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

        try
        {
            string sourcePath =
                WindowsFileBrowser.Browse(
                    Application.streamingAssetsPath
                );

            if (string.IsNullOrWhiteSpace(sourcePath))
                return;

            if (!ValidateMissionFile(
                sourcePath,
                out string validationMessage))
            {
                Debug.LogWarning(
                    "Import rejected: " +
                    validationMessage
                );

                fileStatus =
                    "Import rejected: " +
                    validationMessage;

                fileReady = false;

                return;
            }

            Directory.CreateDirectory(
                importedFilesDirectory
            );

            RefreshFiles();

            int existingIndex = Array.FindIndex(
                missionFiles,
                path => string.Equals(
                    Path.GetFullPath(path),
                    Path.GetFullPath(sourcePath),
                    StringComparison.OrdinalIgnoreCase
                )
            );

            if (existingIndex >= 0)
            {
                selectedIndex = existingIndex;

                UpdateSelection();

                return;
            }

            string destinationPath =
                GetUniqueDestination(sourcePath);

            File.Copy(
                sourcePath,
                destinationPath,
                false
            );

            selectedFilePath = destinationPath;

            RefreshFiles();

            Debug.Log(
                "Mission file imported: " +
                destinationPath
            );
        }
        catch (Exception e)
        {
            fileStatus = "Mission file import failed";
            fileReady = false;

            Debug.LogWarning(
                "Import failed: " + e.Message
            );
        }

#else

        fileStatus =
            "File browsing is available on Windows only";

#endif
    }

    string GetUniqueDestination(string sourcePath)
    {
        string fileName =
            Path.GetFileNameWithoutExtension(sourcePath);

        string extension =
            Path.GetExtension(sourcePath);

        string destination = Path.Combine(
            importedFilesDirectory,
            fileName + extension
        );

        int counter = 1;

        while (File.Exists(destination))
        {
            destination = Path.Combine(
                importedFilesDirectory,
                fileName +
                "_" +
                counter +
                extension
            );

            counter++;
        }

        return destination;
    }

    // ==========================================
    // FILE VALIDATION
    // ==========================================

    bool ValidateSelectedFile()
    {
        fileReady = ValidateMissionFile(
            selectedFilePath,
            out string message
        );

        fileStatus = message;

        return fileReady;
    }

    bool ValidateMissionFile(
        string path,
        out string message)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            message = "No mission file selected";

            return false;
        }

        if (!string.Equals(
            Path.GetExtension(path),
            ".ndjson",
            StringComparison.OrdinalIgnoreCase))
        {
            message = "File must be NDJSON";

            return false;
        }

        if (!File.Exists(path))
        {
            message = "Mission file not found";

            return false;
        }

        try
        {
            foreach (string line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                JObject frame = JObject.Parse(line);

                if ((string)frame["schema"] != "smo-vr/1")
                {
                    message = "Unsupported telemetry schema";

                    return false;
                }

                string type = (string)frame["type"];

                if (type == "hello")
                    continue;

                if (type != "state")
                {
                    message = "Invalid telemetry message";

                    return false;
                }

                if (frame["seq"] == null ||
                    frame["met_s"] == null ||
                    frame["sim_time"] == null ||
                    frame["orbit"] == null ||
                    frame["attitude"] == null ||
                    frame["earth"] == null ||
                    frame["sun"] == null ||
                    frame["deploy"] == null ||
                    frame["mission"] == null)
                {
                    message =
                        "Required telemetry fields missing";

                    return false;
                }

                message = "Mission file ready";

                return true;
            }

            message = "No telemetry state frames found";
        }
        catch (Exception e)
        {
            message =
                "Invalid or unreadable NDJSON file";

            Debug.LogWarning(e.Message);
        }

        return false;
    }

    // ==========================================
    // START SIMULATION
    // ==========================================

    public void StartSimulation()
    {
        if (!ValidateSelectedFile())
        {
            Debug.LogWarning(
                "Cannot start simulation: " + fileStatus
            );

            return;
        }

        string directory =
            Path.GetDirectoryName(selectedFilePath);

        if (string.Equals(
            directory,
            Application.streamingAssetsPath,
            StringComparison.OrdinalIgnoreCase))
        {
            SelectedMissionFile = selectedFile;
        }
        else
        {
            SelectedMissionFile = selectedFilePath;
        }

        Debug.Log(
            "Selected mission file: " +
            SelectedMissionFile
        );

        SceneManager.LoadScene(simulationSceneName);
    }

    // ==========================================
    // GUI STYLING
    // ==========================================

    void CreateStyles()
    {
        titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.fontSize = 17;
        titleStyle.fontStyle = FontStyle.Bold;

        titleStyle.normal.textColor =
            new Color(0.45f, 0.75f, 1f);

        fileStyle = new GUIStyle(GUI.skin.label);
        fileStyle.fontSize = 17;

        fileStyle.alignment =
            TextAnchor.MiddleCenter;

        fileStyle.normal.textColor = Color.white;

        fileStyle.clipping = TextClipping.Clip;

        statusStyle = new GUIStyle(GUI.skin.label);
        statusStyle.fontSize = 14;

        buttonStyle = new GUIStyle(GUI.skin.button);
        buttonStyle.fontSize = 18;
        buttonStyle.fontStyle = FontStyle.Bold;

        buttonStyle.normal.textColor = Color.white;
    }

    void DrawRectangle(Rect rect, Color color)
    {
        Color previousColor = GUI.color;

        GUI.color = color;

        GUI.DrawTexture(
            rect,
            Texture2D.whiteTexture
        );

        GUI.color = previousColor;
    }

    // ==========================================
    // OPTIONAL DESKTOP MISSION FILE PANEL
    // ==========================================

    void OnGUI()
    {
        if (!showDesktopUI)
            return;

        if (titleStyle == null)
            CreateStyles();

        Color previousColor = GUI.color;

        Color previousContentColor =
            GUI.contentColor;

        Color previousBackgroundColor =
            GUI.backgroundColor;

        int previousDepth = GUI.depth;

        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUI.depth = -10;

        float width = Mathf.Min(
            panelWidth,
            Screen.width - margin * 2
        );

        float x = Screen.width - width - margin;

        float y =
            Screen.height - panelHeight - margin;

        Rect panel = new Rect(
            x,
            y,
            width,
            panelHeight
        );

        DrawRectangle(
            panel,
            new Color(0.04f, 0.08f, 0.15f, 0.95f)
        );

        DrawRectangle(
            new Rect(x, y, width, 3),
            new Color(0.25f, 0.65f, 1f)
        );

        GUI.Label(
            new Rect(
                x + 15,
                y + 10,
                width - 30,
                25
            ),
            "MISSION TELEMETRY FILE",
            titleStyle
        );

        Rect fileBox = new Rect(
            x + 55,
            y + 45,
            width - 110,
            38
        );

        DrawRectangle(
            fileBox,
            new Color(0.10f, 0.18f, 0.30f)
        );

        GUI.Label(
            fileBox,
            string.IsNullOrEmpty(selectedFile)
                ? "No file selected"
                : selectedFile,
            fileStyle
        );

        GUI.backgroundColor =
            new Color(0.25f, 0.45f, 0.7f);

        if (GUI.Button(
            new Rect(x + 12, y + 45, 35, 38),
            "<",
            buttonStyle))
        {
            PreviousFile();
        }

        if (GUI.Button(
            new Rect(
                x + width - 47,
                y + 45,
                35,
                38
            ),
            ">",
            buttonStyle))
        {
            NextFile();
        }

        statusStyle.normal.textColor = fileReady
            ? new Color(0.35f, 1f, 0.65f)
            : new Color(1f, 0.4f, 0.4f);

        GUI.Label(
            new Rect(
                x + 15,
                y + 90,
                width - 30,
                25
            ),
            fileStatus,
            statusStyle
        );

        statusStyle.normal.textColor =
            new Color(0.65f, 0.75f, 0.85f);

        string counter = missionFiles.Length > 0
            ? "File " + (selectedIndex + 1) +
              " of " + missionFiles.Length
            : "0 files available";

        GUI.Label(
            new Rect(
                x + 15,
                y + 120,
                width - 235,
                25
            ),
            counter,
            statusStyle
        );

        if (GUI.Button(
            new Rect(
                x + width - 215,
                y + 115,
                95,
                28
            ),
            "Refresh"))
        {
            RefreshFiles();
        }

        GUI.backgroundColor =
            new Color(0.35f, 0.65f, 0.9f);

        if (GUI.Button(
            new Rect(
                x + width - 110,
                y + 115,
                95,
                28
            ),
            "Browse"))
        {
            BrowseMissionFile();
        }

        GUI.color = previousColor;

        GUI.contentColor =
            previousContentColor;

        GUI.backgroundColor =
            previousBackgroundColor;

        GUI.depth = previousDepth;
    }
}