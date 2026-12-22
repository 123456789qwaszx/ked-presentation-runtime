using System;
using System.Collections.Generic;
using UnityEditor;

namespace Ked.Samples.UI.Editor
{
    /// <summary>패키지에서 화면 명세와 그림을 읽고 각 게임의 Assets에 프리팹과 스타일을 저장한다.</summary>
    public static class KedUIUnits
    {
        // Ked.Samples.UI.asmdef의 GUID. 원본 Unity 프로젝트와 로컬 UPM의 가상 경로를 모두 지원한다.
        private const string AssemblyGuid = "a59417b792b445c6b395ed01f9786ffa";
        private static string _root;
        private static UIScreenUnits _rules;

        public static string Root => _root ??= FindRoot();
        public static string CommonDir => Root + "/Common";
        public const string OutputRoot = "Assets/KedUI";
        public const string UnitsDir = OutputRoot + "/Screens";
        public const string OutputCommon = OutputRoot + "/Common";

        public static UIScreenUnits Rules => _rules ??= new UIScreenUnits(Root + "/Screens", CommonDir)
            .WithOutput(UnitsDir, OutputCommon);

        private static string FindRoot()
        {
            string path = AssetDatabase.GUIDToAssetPath(AssemblyGuid);
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("[Ked UI] Ked.Samples.UI.asmdef를 찾지 못했다.");
            return UIPrefabs.DirectoryOf(path);
        }

        public static UISpriteIndex Art(List<string> problems)
        {
            UISpriteIndex index = UISpriteIndex.Build(new[] { Root });
            index.ReportDuplicates(problems);
            return index;
        }
    }
}
