// VFXFinal · INT-4 · contrato v1
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DaVinci.VFXFinal.Catalog;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace DaVinci.VFXFinal.Showcase
{
    /// <summary>
    /// INT-4 · Sonda de humo del ejecutable (DoD 11 y 12, gate Q8). INERTE salvo que la línea de comandos traiga
    /// <c>-vfxSmoke &lt;carpeta&gt;</c>: en el editor, en los tests y en un ejecutable lanzado a mano no hace nada.
    /// Con la bandera: <c>Application.runInBackground = true</c> y vsync apagado en tiempo de ejecución (sin tocar
    /// PlayerSettings; con vsync el cuadro nunca baja de 16,7 ms y no se mide el costo real), espera a que el director
    /// arranque, verifica las 29 estaciones, mide el tiempo real de cada cuadro (Stopwatch) en "ver todos" (10 s) y en
    /// "uno por uno" (2 s por estación, con calentamiento), saca capturas de pantalla (ver todos, panorámica, ayuda y 4
    /// estaciones en su cuadro héroe) y escribe <c>perf_player.json</c> (mismo esquema que PerfTests) y
    /// <c>smoke_player.json</c> (estaciones, errores y excepciones de la consola, capturas). Después cierra la aplicación.
    /// El director llega por referencia serializada (lo arma ShowcaseSceneBuilder): sin búsquedas globales.
    /// Coordinador (ola 5): con <c>-vfxRenderScale &lt;valor&gt;</c> además, y sólo en un ejecutable, cambia EN MEMORIA la
    /// escala de render del asset de URP activo (el archivo del proyecto no se toca) para medir lo que daría la decisión
    /// Q3 de la Fase 2 (bajar Render Scale a 1,0) sin aplicarla todavía.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShowcaseSmokeProbe : MonoBehaviour
    {
        public const string SmokeArgument = "-vfxSmoke";
        public const string RenderScaleArgument = "-vfxRenderScale";
        public const int ExpectedStations = 29;
        public const string PerfFile = "perf_player.json";
        public const string SmokeFile = "smoke_player.json";

        private const float AllSeconds = 10f;
        private const float SingleSeconds = 2f;
        private const float WarmupAllSeconds = 1f;
        private const float WarmupSingleSeconds = 0.5f;
        private const float PanoramaSeconds = 3f;
        private const float StartTimeoutSeconds = 60f;
        private const float WatchdogSeconds = 300f;
        private const double GateSingleMs = 16.6;
        private const double GateAllMs = 33.3;

        /// <summary>Estaciones que además se fotografían en su cuadro héroe (captureAtSeconds).</summary>
        private static readonly string[] ShotCodes = { "SH-EL-01", "PS-01", "EC-01", "EX-06" };

        [SerializeField] private ShowcaseDirector director;

        private readonly List<string> _errors = new List<string>();
        private string _folder;
        private bool _active;
        private bool _finished;
        private float _deadline;
        private SmokeReport _smoke;
        private PerfReport _perf;

        /// <summary>Para ShowcaseSceneBuilder.</summary>
        public void Configure(ShowcaseDirector target)
        {
            director = target;
        }

        /// <summary>true si esta corrida del ejecutable es la de humo (vino <c>-vfxSmoke &lt;carpeta&gt;</c>).</summary>
        public bool Active => _active;

        /// <summary>Carpeta de <c>-vfxSmoke</c> en la línea de comandos, o null si no vino (la sonda queda inerte).</summary>
        public static string FolderFromCommandLine()
        {
            return ValueAfter(SmokeArgument);
        }

        /// <summary>Valor que sigue a <paramref name="argument"/> en la línea de comandos, o null.</summary>
        private static string ValueAfter(string argument)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], argument, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string value = args[i + 1];
                if (!string.IsNullOrWhiteSpace(value) && !value.StartsWith("-", StringComparison.Ordinal))
                {
                    return value.Trim().Trim('"');
                }
            }

            return null;
        }

        /// <summary>
        /// Sólo en la corrida de humo de un ejecutable: aplica <c>-vfxRenderScale</c> al asset de URP activo (en memoria:
        /// en un ejecutable el asset no se guarda) y devuelve la escala efectiva. En el editor se ignora, porque ahí
        /// cambiaría el asset en disco.
        /// </summary>
        private float ApplyRenderScaleOverride()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
            {
                return 0f;
            }

            string value = ValueAfter(RenderScaleArgument);
            if (!string.IsNullOrEmpty(value))
            {
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale) || scale < 0.1f || scale > 2f)
                {
                    _smoke.problems.Add(RenderScaleArgument + " inválido: " + value);
                }
                else if (Application.isEditor)
                {
                    _smoke.problems.Add(RenderScaleArgument + " se ignora en el editor (cambiaría el asset en disco)");
                }
                else
                {
                    asset.renderScale = scale;
                }
            }

            _smoke.msaa = asset.msaaSampleCount;
            _smoke.hdr = asset.supportsHDR;
            return asset.renderScale;
        }

        private void Awake()
        {
            _folder = FolderFromCommandLine();
            if (string.IsNullOrEmpty(_folder))
            {
                enabled = false;   // corrida normal: la sonda no hace nada
                return;
            }

            _active = true;
            Application.logMessageReceived += OnLog;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            _deadline = Time.realtimeSinceStartup + WatchdogSeconds;
            _smoke = new SmokeReport
            {
                generatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                folder = _folder,
                device = SystemInfo.graphicsDeviceName,
                developmentBuild = Debug.isDebugBuild,
                vSyncCount = QualitySettings.vSyncCount,
            };
            _perf = new PerfReport
            {
                device = SystemInfo.graphicsDeviceName,
                quality = QualitySettings.names.Length > 0 ? QualitySettings.names[QualitySettings.GetQualityLevel()] : string.Empty,
                batchMode = Application.isBatchMode,
                gateSingleMs = GateSingleMs,
                gateAllMs = GateAllMs,
            };
            _smoke.renderScale = ApplyRenderScaleOverride();
            _perf.renderScale = _smoke.renderScale;

            try
            {
                Directory.CreateDirectory(_folder);
            }
            catch (Exception exception)
            {
                _errors.Add("No se pudo crear la carpeta de humo " + _folder + ": " + exception.Message);
            }
        }

        private void Start()
        {
            if (_active)
            {
                StartCoroutine(Run());
            }
        }

        private void Update()
        {
            if (_active && !_finished && Time.realtimeSinceStartup > _deadline)
            {
                _smoke.problems.Add("la sonda pasó los " + WatchdogSeconds + " s: se corta y se escribe lo medido");
                Finish();
            }
        }

        private void OnDestroy()
        {
            if (_active)
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors.Add(type + ": " + condition + (type == LogType.Exception ? "\n" + stackTrace : string.Empty));
            }
        }

        // ------------------------------------------------------------------ recorrido

        private IEnumerator Run()
        {
            if (director == null)
            {
                _smoke.problems.Add("la sonda no tiene referencia al ShowcaseDirector (regenerar la escena)");
                Finish();
                yield break;
            }

            float waitUntil = Time.realtimeSinceStartup + StartTimeoutSeconds;
            while (!director.IsStarted && Time.realtimeSinceStartup < waitUntil)
            {
                yield return null;
            }

            for (int i = 0; i < 30; i++)
            {
                yield return null;   // que se acomoden la cámara y los primeros cuadros (compilación de shaders)
            }

            _smoke.directorStarted = director.IsStarted;
            _smoke.screen = Screen.width + "x" + Screen.height;
            _perf.screen = _smoke.screen;
            IReadOnlyList<StationRoot> stations = director.Stations;
            _smoke.stations = stations.Count;
            for (int i = 0; i < stations.Count; i++)
            {
                _smoke.codes.Add(stations[i] != null ? stations[i].EffectCode : "(nula)");
            }

            if (stations.Count != ExpectedStations)
            {
                _smoke.problems.Add("el showcase tiene " + stations.Count + " estaciones (se esperaban " + ExpectedStations + ")");
            }

            // 1 · Ver todos, con la cámara del selector (igual que PerfTests).
            director.SetMode(ShowcaseMode.All);
            yield return Measure(WarmupAllSeconds, null);
            var all = new List<double>();
            yield return Measure(AllSeconds, all);
            _perf.all = Summarize("Todos", string.Empty, all, GateAllMs);
            yield return Screenshot("todos.png");

            // 2 · Panorámica de "ver todos" (cámara libre arriba de las estaciones: todas a la vista y activas).
            yield return Panorama(stations);

            // 3 · Ayuda (H).
            director.HelpVisible = true;
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            yield return Screenshot("ayuda.png");
            director.HelpVisible = false;

            // 4 · Uno por uno: 2 s por estación (con calentamiento) y captura del héroe de 4 estaciones.
            director.SetMode(ShowcaseMode.Single);
            for (int i = 0; i < stations.Count; i++)
            {
                StationRoot station = stations[i];
                if (station == null)
                {
                    continue;
                }

                director.Focus(i);
                if (director.Rig != null)
                {
                    director.Rig.FocusOn(station, true);
                }

                if (Array.IndexOf(ShotCodes, station.EffectCode) >= 0)
                {
                    yield return HeroShot(station);
                }

                yield return Measure(WarmupSingleSeconds, null);
                var frames = new List<double>();
                yield return Measure(SingleSeconds, frames);
                EffectDefinition definition = station.Definition;
                _perf.stations.Add(Summarize(station.EffectCode, definition != null ? definition.Slug : string.Empty, frames, GateSingleMs));
            }

            Finish();
        }

        private IEnumerator Panorama(IReadOnlyList<StationRoot> stations)
        {
            ShowcaseCameraRig rig = director.Rig;
            Camera camera = director.MainCamera;
            if (rig == null || camera == null || stations.Count == 0)
            {
                _smoke.problems.Add("sin cámara o rig para la panorámica");
                yield break;
            }

            PanoramaPose(stations, out Vector3 eye, out Vector3 target, out float farClip);
            float previousFar = camera.farClipPlane;
            director.Execute(ShowcaseCommand.FreeCamera, 0);
            rig.Snap(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            camera.farClipPlane = Mathf.Max(previousFar, farClip);
            yield return Measure(WarmupAllSeconds, null);
            var frames = new List<double>();
            yield return Measure(PanoramaSeconds, frames);
            _smoke.allPanorama = Summarize("TodosPanoramica", string.Empty, frames, GateAllMs);
            yield return Screenshot("todos_panoramica.png");
            camera.farClipPlane = previousFar;
            if (rig.Mode == CameraRigMode.Free)
            {
                director.Execute(ShowcaseCommand.FreeCamera, 0);   // vuelve al selector
            }

            if (director.Focused != null)
            {
                rig.FocusOn(director.Focused, true);
            }

            yield return null;
        }

        /// <summary>Misma pose que la panorámica de las capturas: arriba del centro de las estaciones, mirando a la fila cercana.</summary>
        private static void PanoramaPose(IReadOnlyList<StationRoot> stations, out Vector3 eye, out Vector3 target, out float farClip)
        {
            var bounds = new Bounds(stations[0] != null ? stations[0].transform.position : Vector3.zero, Vector3.zero);
            for (int i = 1; i < stations.Count; i++)
            {
                if (stations[i] != null)
                {
                    bounds.Encapsulate(stations[i].transform.position);
                }
            }

            float size = Mathf.Max(bounds.size.x, bounds.size.z) + 12f;
            target = bounds.center - new Vector3(0f, 0f, size * 0.07f);
            eye = target + new Vector3(0f, size * 1.05f, -size * 0.5f);
            farClip = size * 3f;
        }

        private IEnumerator HeroShot(StationRoot station)
        {
            EffectDefinition definition = station.Definition;
            float hero = definition != null ? definition.CaptureAtSeconds : 1f;
            station.RestartLoop();
            float waitUntil = Time.realtimeSinceStartup + station.LoopSeconds + 5f;
            while (station.LoopTime < hero && Time.realtimeSinceStartup < waitUntil)
            {
                yield return null;
            }

            yield return Screenshot(station.EffectCode + ".png");
        }

        /// <summary>Tiempo real de cada cuadro durante <paramref name="seconds"/> (si <paramref name="frames"/> es null, sólo espera).</summary>
        private static IEnumerator Measure(float seconds, List<double> frames)
        {
            Stopwatch total = Stopwatch.StartNew();
            Stopwatch frame = Stopwatch.StartNew();
            while (total.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                frames?.Add(frame.Elapsed.TotalMilliseconds);
                frame.Restart();
            }
        }

        private IEnumerator Screenshot(string file)
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(_folder, file), shot.EncodeToPNG());
                _smoke.screenshots.Add(file);
            }
            catch (Exception exception)
            {
                _smoke.problems.Add("captura " + file + ": " + exception.Message);
            }
            finally
            {
                if (shot != null)
                {
                    Destroy(shot);
                }
            }
        }

        private static PerfEntry Summarize(string code, string slug, List<double> frames, double gateMs)
        {
            var entry = new PerfEntry { code = code ?? string.Empty, slug = slug ?? string.Empty, frames = frames.Count, gateMs = gateMs };
            if (frames.Count == 0)
            {
                return entry;
            }

            var sorted = new List<double>(frames);
            sorted.Sort();
            double sum = 0d;
            for (int i = 0; i < sorted.Count; i++)
            {
                sum += sorted[i];
            }

            entry.meanMs = sum / sorted.Count;
            entry.p95Ms = sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(0.95 * sorted.Count) - 1)];
            entry.maxMs = sorted[sorted.Count - 1];
            entry.withinGate = entry.meanMs <= gateMs;
            entry.p95WithinGate = entry.p95Ms <= gateMs;
            return entry;
        }

        // ------------------------------------------------------------------ salida

        private void Finish()
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            StopAllCoroutines();
            _perf.generatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            _perf.allWithinGate = _perf.all.withinGate;
            _perf.stationsWithinGate = _perf.stations.Count > 0;
            for (int i = 0; i < _perf.stations.Count; i++)
            {
                _perf.stationsWithinGate &= _perf.stations[i].withinGate;
            }

            _perf.errorsLogged = _errors.Count;
            _smoke.errorsLogged = _errors.Count;
            _smoke.errors.AddRange(_errors);
            _smoke.ok = _smoke.directorStarted && _smoke.stations == ExpectedStations && _errors.Count == 0 && _smoke.problems.Count == 0;
            _smoke.finishedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            _smoke.seconds = Time.realtimeSinceStartup;
            Write(PerfFile, JsonUtility.ToJson(_perf, true));
            Write(SmokeFile, JsonUtility.ToJson(_smoke, true));
            Debug.Log("[VFXFinal] Humo del ejecutable: " + _smoke.stations + " estaciones, " + _errors.Count + " errores, ver todos "
                + _perf.all.meanMs.ToString("0.0") + " ms (p95 " + _perf.all.p95Ms.ToString("0.0") + ") en " + _folder);
            Application.Quit();
        }

        private void Write(string file, string json)
        {
            try
            {
                File.WriteAllText(Path.Combine(_folder, file), json, new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[VFXFinal] No se pudo escribir " + file + ": " + exception.Message);
            }
        }

        // ------------------------------------------------------------------ registros JSON

        /// <summary>Mismo esquema que el perf.json de PerfTests.</summary>
        [Serializable]
        private sealed class PerfEntry
        {
            public string code = string.Empty;
            public string slug = string.Empty;
            public int frames;
            public double meanMs;
            public double p95Ms;
            public double maxMs;
            public double gateMs;
            public bool withinGate;
            public bool p95WithinGate;
        }

        [Serializable]
        private sealed class PerfReport
        {
            public int schema = 1;
            public string generatedUtc = string.Empty;
            public string device = string.Empty;
            public string screen = string.Empty;
            public string quality = string.Empty;
            public float renderScale;
            public bool batchMode;
            public double gateSingleMs;
            public double gateAllMs;
            public bool allWithinGate;
            public bool stationsWithinGate;
            public int errorsLogged;
            public PerfEntry all = new PerfEntry();
            public List<PerfEntry> stations = new List<PerfEntry>();
        }

        [Serializable]
        private sealed class SmokeReport
        {
            public int schema = 1;
            public string generatedUtc = string.Empty;
            public string finishedUtc = string.Empty;
            public float seconds;
            public string folder = string.Empty;
            public string device = string.Empty;
            public string screen = string.Empty;
            public float renderScale;
            public int msaa;
            public bool hdr;
            public bool developmentBuild;
            public int vSyncCount;
            public bool directorStarted;
            public int stations;
            public List<string> codes = new List<string>();
            public List<string> screenshots = new List<string>();
            public PerfEntry allPanorama = new PerfEntry();
            public int errorsLogged;
            public List<string> errors = new List<string>();
            public List<string> problems = new List<string>();
            public bool ok;
        }
    }
}
