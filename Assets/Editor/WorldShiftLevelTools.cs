using Outlaws.WorldShift;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Editor helpers for level progress and launching the game.</summary>
public static class WorldShiftLevelTools
{
    [MenuItem("The Outlaws/Levels/Reset Level Progress")]
    private static void ResetProgress()
    {
        WorldShiftLevels.ResetProgress();
        Debug.Log("WorldShift level progress cleared. Only Training is open (unless Unlock All is on).");
    }

    [MenuItem("The Outlaws/Levels/Play From Home Screen")]
    private static void PlayFromHome()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/WorldShift_Menu.unity");
        EditorApplication.isPlaying = true;
    }
}
