// VFXFinal · WP-19 · contrato v1
using System;
using System.Collections.Generic;
using System.IO;
using DaVinci.VFXFinal.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityBuildReport = UnityEditor.Build.Reporting.BuildReport;

namespace DaVinci.VFXFinal.Editor.Pipeline
{
    /// <summary>
    /// Build de humo del showcase (anexo D, sección 4): <c>BuildPipeline.BuildPlayer</c> con SÓLO
    /// <c>Scenes/VFX_Showcase.unity</c>, Windows x64, Mono, desarrollo, en <c>&lt;vfxOut&gt;\VFXShowcase.exe</c>.
    /// No modifica <c>EditorBuildSettings</c>. Si el backend de scripting no es Mono, lo cambia sólo durante el build y
    /// lo restaura. Escribe <c>&lt;vfxOut&gt;\build_report.json</c> y <c>smoke_build_&lt;fechahora&gt;.json</c> en reportes.
    /// </summary>
    public static class ShowcaseSmokeBuild
    {
        public const string ScenePath = "Assets/E_VFX/Final/Scenes/VFX_Showcase.unity";
        public const string ExecutableName = "VFXShowcase.exe";
        private const int MaxMessages = 200;

        [Serializable]
        public sealed class Result
        {
            public int schema = 1;
            public string startedUtc = string.Empty;
            public string scene = ScenePath;
            public string output = string.Empty;
            public string result = string.Empty;       // Succeeded, Failed, Cancelled, Unknown
            public bool succeeded;
            public int totalErrors;
            public int totalWarnings;
            public double seconds;
            public long sizeBytes;
            public string scriptingBackend = string.Empty;
            public bool backendRestored = true;
            public List<string> errors = new List<string>();
            public List<string> warnings = new List<string>();

            public bool Succeeded => succeeded;
        }

        public static Result Build(string outputFolder, string reportsDirectory, ILog log)
        {
            DateTime startedLocal = DateTime.Now;
            var result = new Result { startedUtc = ReportWriter.UtcNow() };
            if (string.IsNullOrWhiteSpace(outputFolder))
            {
                throw new ArgumentException("Falta la carpeta de salida (-vfxOut).", nameof(outputFolder));
            }

            Directory.CreateDirectory(outputFolder);
            string executable = Path.Combine(outputFolder, ExecutableName);
            result.output = executable;

            if (AssetDatabase.LoadMainAssetAtPath(ScenePath) == null)
            {
                result.result = "Failed";
                result.errors.Add("No existe " + ScenePath + ": correr GenerateAll primero.");
                log.Error(result.errors[0]);
                WriteReports(result, outputFolder, reportsDirectory, startedLocal, log);
                return result;
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = executable,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development,
            };

            ScriptingImplementation previous = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone);
            bool changedBackend = previous != ScriptingImplementation.Mono2x;
            if (changedBackend)
            {
                log.Warn("El backend de Standalone es " + previous + ": se usa Mono sólo durante el build de humo y se restaura.");
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            }

            result.scriptingBackend = ScriptingImplementation.Mono2x.ToString();
            try
            {
                log.Info("Build de humo: " + ScenePath + " -> " + executable);
                UnityBuildReport report = BuildPipeline.BuildPlayer(options);
                Read(report, result);
            }
            finally
            {
                if (changedBackend)
                {
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, previous);
                    result.backendRestored = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) == previous;
                }
            }

            if (result.succeeded)
            {
                log.Info("Build de humo correcto: " + executable + " (" + result.sizeBytes + " bytes, " + result.totalWarnings
                    + " avisos, " + result.seconds.ToString("0.0") + " s).");
            }
            else
            {
                log.Error("Build de humo con resultado " + result.result + ": " + result.totalErrors + " errores.\n  - "
                    + string.Join("\n  - ", result.errors));
            }

            WriteReports(result, outputFolder, reportsDirectory, startedLocal, log);
            return result;
        }

        private static void Read(UnityBuildReport report, Result result)
        {
            if (report == null)
            {
                result.result = "Unknown";
                result.errors.Add("BuildPipeline.BuildPlayer no devolvió reporte.");
                return;
            }

            BuildSummary summary = report.summary;
            result.result = summary.result.ToString();
            result.succeeded = summary.result == BuildResult.Succeeded;
            result.totalErrors = summary.totalErrors;
            result.totalWarnings = summary.totalWarnings;
            result.seconds = summary.totalTime.TotalSeconds;
            result.sizeBytes = (long)summary.totalSize;

            BuildStep[] steps = report.steps;
            for (int s = 0; steps != null && s < steps.Length; s++)
            {
                BuildStepMessage[] messages = steps[s].messages;
                for (int m = 0; messages != null && m < messages.Length; m++)
                {
                    string text = steps[s].name + ": " + messages[m].content;
                    if ((messages[m].type == UnityEngine.LogType.Error || messages[m].type == UnityEngine.LogType.Exception
                        || messages[m].type == UnityEngine.LogType.Assert) && result.errors.Count < MaxMessages)
                    {
                        result.errors.Add(text);
                    }
                    else if (messages[m].type == UnityEngine.LogType.Warning && result.warnings.Count < MaxMessages)
                    {
                        result.warnings.Add(text);
                    }
                }
            }

            if (!result.succeeded && result.errors.Count == 0)
            {
                result.errors.Add("El build terminó con " + summary.result + " sin mensajes de error (ver el log de Unity).");
            }
        }

        private static void WriteReports(Result result, string outputFolder, string reportsDirectory, DateTime startedLocal, ILog log)
        {
            try
            {
                ReportWriter.Write(outputFolder, "build_report.json", result);
                if (!string.IsNullOrEmpty(reportsDirectory))
                {
                    ReportWriter.Write(reportsDirectory, "smoke_build_" + ReportWriter.Timestamp(startedLocal) + ".json", result);
                }
            }
            catch (IOException exception)
            {
                log.Warn("No se pudo escribir el reporte del build de humo: " + exception.Message);
            }
        }
    }
}
