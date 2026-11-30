using UnityEngine;
using UnityEngine.SceneManagement;

public class ExitMenu : MonoBehaviour
{
    [Header("Settings References")]
    public SatelliteGhostTrail ghostTrail;
    public SatellitePathVisualizer pathVisualizer;
    public SatelliteDataManager dataManager;

    private bool showMenu;
    private bool confirmExit;
    private GUIStyle titleStyle, labelStyle, buttonStyle;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (confirmExit) confirmExit = false;
            else showMenu = !showMenu;
        }
    }

    void OnGUI()
    {
        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        Matrix4x4 oldMatrix = GUI.matrix;
        bool oldEnabled = GUI.enabled;
        GUI.depth = -500;
        GUI.color = Color.white;
        GUI.enabled = true;
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 28;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = Color.white;
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 20;
            labelStyle.normal.textColor = Color.white;
            buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.fontSize = 20;
        }
        if (GUI.Button(new Rect(20, 20, 45, 45), "⚙", buttonStyle))
        {
            showMenu = !showMenu;
            confirmExit = false;
        }
        if (showMenu)
        {
            float scale = Mathf.Min(1f, Mathf.Min(Screen.width / 740f, Screen.height / 780f));
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 680f * scale) / 2f,
                (Screen.height - 700f * scale) / 2f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            DrawMenu();
        }
        GUI.matrix = oldMatrix;
        GUI.color = oldColor;
        GUI.enabled = oldEnabled;
        GUI.depth = oldDepth;
    }

    void Fill(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    void Label(float x, float y, string value)
    {
        GUI.Label(new Rect(x, y, 610, 32), value, labelStyle);
    }

    void DrawMenu()
    {
        Fill(new Rect(0, 0, 680, 700), new Color(0.04f, 0.08f, 0.15f, 0.98f));
        GUI.Box(new Rect(0, 0, 680, 700), "");
        GUI.Label(new Rect(30, 20, 570, 45), "SIMULATION SETTINGS", titleStyle);
        if (GUI.Button(new Rect(610, 20, 40, 40), "X", buttonStyle))
        { showMenu = false; confirmExit = false; return; }
        if (confirmExit)
        {
            Label(30, 210, "Do you really want to exit the simulation?");
            if (GUI.Button(new Rect(30, 280, 300, 50), "Yes, exit", buttonStyle))
                SceneManager.LoadScene("MainMenu");
            if (GUI.Button(new Rect(350, 280, 300, 50), "Cancel", buttonStyle))
                confirmExit = false;
            return;
        }
        Label(30, 80, "Master volume: " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%");
        AudioListener.volume = GUI.HorizontalSlider(new Rect(30, 125, 620, 24), AudioListener.volume, 0f, 1f);
        Fill(new Rect(30, 160, 620, 1), new Color(0.3f, 0.4f, 0.55f));
        GUI.enabled = ghostTrail != null;
        bool visible = ghostTrail != null && ghostTrail.GhostVisible;
        Label(30, 180, "Ghost satellite: " + (visible ? "ON" : "OFF"));
        if (GUI.Button(new Rect(520, 180, 130, 35), visible ? "Turn off" : "Turn on", buttonStyle) && ghostTrail != null)
            ghostTrail.SetGhostVisible(!visible);
        GUI.enabled = visible;
        float delay = ghostTrail != null ? ghostTrail.delaySeconds : 0.3f;
        Label(30, 230, "Ghost delay: " + delay.ToString("F1") + " s");
        float newDelay = GUI.HorizontalSlider(new Rect(30, 275, 620, 24), delay, 0.1f, 3f);
        if (ghostTrail != null && visible) ghostTrail.delaySeconds = Mathf.Round(newDelay * 10f) / 10f;
        GUI.enabled = true;
        Fill(new Rect(30, 310, 620, 1), new Color(0.3f, 0.4f, 0.55f));
        bool fileMode = dataManager != null && dataManager.inputMode == SatelliteDataManager.InputMode.FilePlayback;
        float speed = dataManager != null ? dataManager.playbackSpeed : 1f;
        Label(30, 330, fileMode ? "Mission speed: " + speed.ToString("F2") + "x" : "Mission speed: unavailable (live or unassigned)");
        GUI.enabled = fileMode && !dataManager.playbackFinished;
        float newSpeed = GUI.HorizontalSlider(new Rect(30, 375, 620, 24), speed, 0.25f, 4f);
        if (GUI.enabled) dataManager.playbackSpeed = Mathf.Round(newSpeed * 4f) / 4f;
        GUI.enabled = true;
        Fill(new Rect(30, 410, 620, 1), new Color(0.3f, 0.4f, 0.55f));
        GUI.enabled = pathVisualizer != null;
        bool pathOn = pathVisualizer != null && pathVisualizer.PathVisible;
        Label(30, 430, "Orbital path: " + (pathOn ? "ON" : "OFF"));
        if (GUI.Button(new Rect(520, 430, 130, 35), pathOn ? "Turn off" : "Turn on", buttonStyle) && pathVisualizer != null)
            pathVisualizer.SetPathVisible(!pathOn);
        GUI.enabled = true;
        if (GUI.Button(new Rect(30, 505, 620, 45), "Restore Default Settings", buttonStyle))
        {
            AudioListener.volume = 1f;
            if (pathVisualizer != null) pathVisualizer.SetPathVisible(true);
            if (ghostTrail != null) { ghostTrail.delaySeconds = 0.3f; ghostTrail.SetGhostVisible(true); }
            if (dataManager != null) dataManager.playbackSpeed = 1f;
        }
        if (GUI.Button(new Rect(30, 565, 620, 48), "Resume Simulation", buttonStyle)) showMenu = false;
        if (GUI.Button(new Rect(30, 625, 620, 48), "Exit Simulation", buttonStyle)) confirmExit = true;
    }
}
