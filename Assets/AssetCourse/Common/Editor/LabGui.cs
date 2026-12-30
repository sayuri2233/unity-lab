using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AssetCourse.Common.Editor
{
    public readonly struct LabResult
    {
        public readonly bool Passed;
        public readonly string Message;

        public LabResult(bool passed, string message)
        {
            Passed = passed;
            Message = message;
        }
    }

    /// <summary>各阶段实验窗口共用的界面。</summary>
    public static class LabGui
    {
        public static void Header(CourseWorkspace workspace)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("打开指导文档"))
                    AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(workspace.Root + "/README.md"));
                if (GUILayout.Button("打开场景") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(workspace.ScenePath);
                if (GUILayout.Button("重置环境"))
                    RunDestructive(workspace.Reset);
            }
        }

        public static void Section(string title, string goal)
        {
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(goal, EditorStyles.wordWrappedMiniLabel);
        }

        public static void Buttons(ref LabResult? result, Action breakAction, Func<LabResult> check)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (breakAction != null && GUILayout.Button("制造事故") && RunDestructive(breakAction))
                    result = null;
                if (GUILayout.Button("检查"))
                    result = check();
            }

            Result(result);
        }

        public static void Result(LabResult? result)
        {
            if (result is { } r)
                EditorGUILayout.HelpBox((r.Passed ? "通过：" : "未通过：") + r.Message, r.Passed ? MessageType.Info : MessageType.Warning);
        }

        public static bool RunDestructive(Action action)
        {
            if (!EditorUtility.DisplayDialog("重置 Work 目录", "Work 目录里的内容会全部恢复成初始状态，你在里面的改动会丢失。", "继续", "取消"))
                return false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;
            action();
            return true;
        }
    }
}
