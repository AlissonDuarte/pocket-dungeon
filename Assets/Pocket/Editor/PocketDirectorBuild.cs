using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace PocketDungeon.Editor
{
    public static class PocketDirectorBuild
    {
        public static void Windows()
        {
            string destination = Path.GetFullPath("BuildDirector/Pocket Dungeon Director.exe");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Pocket/Library.unity" },
                locationPathName = destination,
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = new[] { "POCKET_DIRECTOR" }
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Modo Diretor: " + report.summary.result);
        }
    }
}
