using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AssetCourse.Stage01.Editor
{
    public class Stage01Window : EditorWindow
    {
        [SerializeField] string m_TextureGuid, m_RendererId, m_CatalogId, m_SceneId;
        [SerializeField] bool m_ShowInspector;
        readonly LabResult?[] m_Results = new LabResult?[6];
        Vector2 m_Scroll;

        [MenuItem("Asset Course/Stage 01 身份与引用")]
        static void Open() => GetWindow<Stage01Window>("Stage 01").minSize = new Vector2(420, 480);

        void OnSelectionChange() => Repaint();

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("打开指导文档"))
                    AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(Stage01Lab.Root + "/README.md"));
                if (GUILayout.Button("打开场景") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(Stage01Lab.Work + "/" + Stage01Lab.Scene);
                if (GUILayout.Button("重置环境"))
                    RunDestructive(Stage01Lab.ResetWork);
            }

            Section("实验 1  顺藤摸瓜", "用文本编辑器打开 Work 里的文件，找出四个 ID。");
            m_TextureGuid = EditorGUILayout.TextField("① 贴图 guid", m_TextureGuid);
            m_RendererId = EditorGUILayout.TextField("② MeshRenderer fileID", m_RendererId);
            m_CatalogId = EditorGUILayout.TextField("③ 图鉴指向的 fileID", m_CatalogId);
            m_SceneId = EditorGUILayout.TextField("④ m_SourcePrefab fileID", m_SceneId);
            Buttons(1, null, () => Stage01Lab.CheckReading(m_TextureGuid, m_RendererId, m_CatalogId, m_SceneId));

            Section("实验 2  改名和移动", "在 Project 窗口里把 M_Crate 改名为 M_Box，移到 Work/Materials/。");
            Buttons(2, null, Stage01Lab.CheckRename);

            Section("实验 3  事故：贴图丢了", "有人在资源管理器里移动了贴图，漏掉了 .meta。");
            Buttons(3, Stage01Lab.BreakTexture, Stage01Lab.CheckTexture);

            Section("实验 4  事故：组件引用丢了", "有人把 Crate 组件删掉又加了回来。");
            Buttons(4, Stage01Lab.BreakComponent, Stage01Lab.CheckComponent);

            Section("实验 5  写一个引用查找器", "完成 Editor/Exercise/ReferenceFinder.cs。");
            Buttons(5, null, Stage01Lab.CheckFinder);

            DrawIdInspector();
            EditorGUILayout.EndScrollView();
        }

        static void Section(string title, string goal)
        {
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(goal, EditorStyles.wordWrappedMiniLabel);
        }

        void Buttons(int index, Action breakAction, Func<LabResult> check)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (breakAction != null && GUILayout.Button("制造事故") && RunDestructive(breakAction))
                    m_Results[index] = null;
                if (GUILayout.Button("检查"))
                    m_Results[index] = check();
            }

            if (m_Results[index] is { } result)
                EditorGUILayout.HelpBox((result.Passed ? "通过：" : "未通过：") + result.Message,
                    result.Passed ? MessageType.Info : MessageType.Warning);
        }

        static bool RunDestructive(Action action)
        {
            if (!EditorUtility.DisplayDialog("重置 Work 目录", "Work 目录里的内容会全部恢复成初始状态，你在里面的改动会丢失。", "继续", "取消"))
                return false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;
            action();
            return true;
        }

        void DrawIdInspector()
        {
            EditorGUILayout.Space(12);
            m_ShowInspector = EditorGUILayout.Foldout(m_ShowInspector, "ID 查看器（做完实验 1 再用）", true);
            if (!m_ShowInspector)
                return;

            var target = Selection.activeObject;
            if (target == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out var guid, out long fileId))
            {
                EditorGUILayout.HelpBox("在 Project 窗口选中一个资源。场景里的物体没有 guid，不会显示。", MessageType.None);
                return;
            }

            Row(target, guid, fileId);
            if (target is GameObject go)
                foreach (var component in go.GetComponents<Component>())
                    if (component != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(component, out guid, out long id))
                        Row(component, guid, id);
        }

        static void Row(UnityEngine.Object obj, string guid, long fileId)
        {
            EditorGUILayout.LabelField(obj.GetType().Name + "  " + obj.name, EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel($"guid: {guid}\nfileID: {fileId}", GUILayout.Height(30));
        }
    }
}
