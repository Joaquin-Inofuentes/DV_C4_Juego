// VFXFinal · WP-18 · contrato v1
using System.Collections;
using System.Collections.Generic;
using DaVinci.VFXFinal.Showcase;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace DaVinci.VFXFinal.Tests.PlayMode
{
    /// <summary>
    /// Humo del showcase (gate G2): carga la escena generada <c>Scenes/VFX_Showcase.unity</c>, entra en Play sin
    /// errores, tiene 29 estaciones, responde a modos y navegación por <see cref="IShowcaseCommandSink"/> (sin teclado)
    /// y una vuelta del loop dura LoopSeconds (tolerancia 0,1 s). Necesita la escena generada por GenerateAll.
    /// </summary>
    [TestFixture]
    [Category("Showcase")]
    public sealed class ShowcaseSmokeTests
    {
        private const string ScenePath = "Assets/E_VFX/Final/Scenes/VFX_Showcase.unity";
        private const int ExpectedStations = 29;
        private const float LoopTolerance = 0.1f;
        private const float StepSeconds = 1f / 60f;

        private ShowcaseDirector _director;

        [UnitySetUp]
        public IEnumerator LoadShowcase()
        {
#if UNITY_EDITOR
            Assert.That(System.IO.File.Exists(ScenePath), Is.True, "Falta " + ScenePath + ": correr GenerateAll antes de los tests.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("ShowcaseSmokeTests carga la escena con EditorSceneManager: sólo corre en el editor.");
#endif
            yield return null;
            yield return null;
            _director = Object.FindObjectOfType<ShowcaseDirector>();
            Assert.That(_director, Is.Not.Null, "La escena no tiene ShowcaseDirector.");
        }

        [UnityTest]
        public IEnumerator Scene_EntersPlayWithoutErrors()
        {
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Assert.That(_director.IsStarted, Is.True);
            Assert.That(_director.Focused, Is.Not.Null, "Siempre hay una estación enfocada.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Scene_Has29StationsWithFichas()
        {
            yield return null;
            IReadOnlyList<StationRoot> stations = _director.Stations;
            Assert.That(stations.Count, Is.EqualTo(ExpectedStations));

            var codes = new HashSet<string>();
            for (int i = 0; i < stations.Count; i++)
            {
                StationRoot station = stations[i];
                Assert.That(station, Is.Not.Null, "estación " + i);
                Assert.That(station.IsInitialized, Is.True, station.name);
                Assert.That(station.Composition, Is.Not.Null, station.name + " sin SceneCompositionRoot");
                Assert.That(station.Composition.IsBuilt, Is.True, station.name + " sin ámbito construido");
                Assert.That(station.Ficha, Is.Not.Null, station.name + " sin ficha");
                Assert.That(codes.Add(station.EffectCode), Is.True, "código repetido: " + station.EffectCode);
            }

            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ModesAndNavigation_ThroughCommandSink()
        {
            _director.AutoStep = false;
            yield return null;
            IShowcaseCommandSink sink = _director;
            int count = _director.Stations.Count;

            Assert.That(_director.Mode, Is.EqualTo(ShowcaseMode.All));
            sink.Execute(ShowcaseCommand.ToggleMode, 0);
            Assert.That(_director.Mode, Is.EqualTo(ShowcaseMode.Single));
            AssertOnlyFocusedRuns();

            sink.Execute(ShowcaseCommand.Next, 0);
            Assert.That(_director.FocusedIndex, Is.EqualTo(1));
            AssertOnlyFocusedRuns();
            sink.Execute(ShowcaseCommand.Previous, 0);
            Assert.That(_director.FocusedIndex, Is.EqualTo(0));
            sink.Execute(ShowcaseCommand.Previous, 0);
            Assert.That(_director.FocusedIndex, Is.EqualTo(count - 1), "Anterior desde la primera vuelve a la última");
            sink.Execute(ShowcaseCommand.Next, 0);
            Assert.That(_director.FocusedIndex, Is.EqualTo(0), "Siguiente desde la última vuelve a la primera");

            sink.Execute(ShowcaseCommand.GotoRow, 3);
            Assert.That(_director.Focused.Row, Is.EqualTo(3));
            for (int i = 0; i < _director.FocusedIndex; i++)
            {
                Assert.That(_director.Stations[i].Row, Is.Not.EqualTo(3), "GotoRow enfoca la PRIMERA estación de la fila");
            }

            sink.Execute(ShowcaseCommand.ToggleMode, 0);
            Assert.That(_director.Mode, Is.EqualTo(ShowcaseMode.All));
            for (int i = 0; i < count; i++)
            {
                Assert.That(_director.Stations[i].Activity, Is.Not.EqualTo(StationActivity.Dormant), "en Ver todos corren todas");
            }

            StationRoot focused = _director.Focused;
            _director.Step(0.5f);
            sink.Execute(ShowcaseCommand.PauseResume, 0);
            Assert.That(_director.Paused, Is.True);
            float frozen = focused.LoopTime;
            _director.Step(0.5f);
            Assert.That(focused.LoopTime, Is.EqualTo(frozen), "en pausa el loop no avanza");
            sink.Execute(ShowcaseCommand.PauseResume, 0);
            Assert.That(_director.Paused, Is.False);

            sink.Execute(ShowcaseCommand.RestartLoop, 0);
            Assert.That(focused.LoopTime, Is.EqualTo(0f));
            sink.Execute(ShowcaseCommand.Interact, 0);

            sink.Execute(ShowcaseCommand.ToggleFichas, 0);
            Assert.That(_director.FichasVisible, Is.False);
            Assert.That(focused.Ficha.gameObject.activeSelf, Is.False);
            sink.Execute(ShowcaseCommand.ToggleFichas, 0);
            Assert.That(focused.Ficha.gameObject.activeSelf, Is.True);

            bool help = _director.HelpVisible;
            sink.Execute(ShowcaseCommand.Help, 0);
            Assert.That(_director.HelpVisible, Is.EqualTo(!help));

            sink.Execute(ShowcaseCommand.Tour, 0);
            Assert.That(_director.Rig.Mode, Is.EqualTo(CameraRigMode.Tour));
            _director.Step(StepSeconds);
            sink.Execute(ShowcaseCommand.Tour, 0);
            Assert.That(_director.Rig.Mode, Is.EqualTo(CameraRigMode.Selector));
            sink.Execute(ShowcaseCommand.FreeCamera, 0);
            Assert.That(_director.Rig.Mode, Is.EqualTo(CameraRigMode.Free));
            sink.Execute(ShowcaseCommand.FreeCamera, 0);
            Assert.That(_director.Rig.Mode, Is.EqualTo(CameraRigMode.Selector));

            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator OneLoop_LastsLoopSeconds()
        {
            _director.AutoStep = false;
            _director.Paused = false;
            yield return null;
            _director.SetMode(ShowcaseMode.Single);
            _director.Focus(0);
            StationRoot station = _director.Focused;
            Assert.That(station.Activity, Is.EqualTo(StationActivity.Active));
            station.RestartLoop();

            int startLoops = station.LoopCount;
            float loopSeconds = station.LoopSeconds;
            float elapsed = 0f;
            int steps = 0;
            while (station.LoopCount == startLoops && elapsed < loopSeconds + 2f)
            {
                _director.Step(StepSeconds);
                elapsed += StepSeconds;
                if (++steps % 30 == 0)
                {
                    yield return null;
                }
            }

            Assert.That(station.LoopCount, Is.EqualTo(startLoops + 1), "la vuelta no terminó");
            Assert.That(elapsed, Is.EqualTo(loopSeconds).Within(LoopTolerance));
            Assert.That(station.LoopTime, Is.LessThan(StepSeconds + 1e-3f), "la vuelta nueva arranca en 0");
            Assert.That(station.IsRunning, Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        private void AssertOnlyFocusedRuns()
        {
            IReadOnlyList<StationRoot> stations = _director.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                StationActivity expected = i == _director.FocusedIndex ? StationActivity.Active : StationActivity.Dormant;
                Assert.That(stations[i].Activity, Is.EqualTo(expected), stations[i].name);
            }
        }
    }
}
