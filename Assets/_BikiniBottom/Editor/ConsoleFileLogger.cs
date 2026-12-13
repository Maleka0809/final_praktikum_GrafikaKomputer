using System.IO;
using UnityEditor;
using UnityEngine;

namespace BikiniBottom.EditorTools
{
    /// <summary>
    /// Alat bantu debug: menyalin pesan Console Editor ke Temp/editor_console.log, dan menjalankan
    /// re-import aset bila file Temp/reimport.trigger berisi daftar path (satu per baris).
    /// </summary>
    [InitializeOnLoad]
    static class ConsoleFileLogger
    {
        const string LOG = "Temp/editor_console.log";
        const string REIMPORT = "Temp/reimport.trigger";
        static double next;

        static ConsoleFileLogger()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            Application.logMessageReceivedThreaded += OnLog;
            EditorApplication.update -= Watch;
            EditorApplication.update += Watch;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            try
            {
                string extra = type == LogType.Error || type == LogType.Exception ? "\n" + stack : "";
                File.AppendAllText(LOG, $"[{System.DateTime.Now:HH:mm:ss}] {type}: {msg}{extra}\n");
            }
            catch (IOException) { }
        }

        static void Watch()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(REIMPORT) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            var paths = File.ReadAllLines(REIMPORT);
            File.Delete(REIMPORT);
            foreach (var p in paths)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                AssetDatabase.ImportAsset(p.Trim(), ImportAssetOptions.ForceUpdate);
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(p.Trim());
                Debug.Log($"[Reimport] {p} -> shader {(sh ? sh.name : "NULL")}" +
                          (sh ? $", error: {ShaderUtil.ShaderHasError(sh)}" : ""));
                if (sh)
                    foreach (var m in ShaderUtil.GetShaderMessages(sh))
                        Debug.Log($"[Reimport] {m.severity}: {m.message} (line {m.line})");
            }
        }
    }
}
