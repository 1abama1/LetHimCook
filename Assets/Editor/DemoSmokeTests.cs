using System;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace LetHimCook.Editor
{
    [InitializeOnLoad]
    public static class DemoSmokeTests
    {
        const string ActiveMode = "LetHimCook.DemoSmoke.Mode";
        const string EditAssembly = "LetHimCook.Tests.EditMode";
        const string PlayAssembly = "LetHimCook.Tests.PlayMode";

        static readonly TestRunnerApi Api = ScriptableObject.CreateInstance<TestRunnerApi>();

        static DemoSmokeTests() => Api.RegisterCallbacks(new Report());

        [MenuItem("Tools/Let Him Cook/Run Demo Smoke Test")]
        public static void Run()
        {
            DemoBuild.ValidateDemo();
            RunPlayMode();
        }

        [MenuItem("Tools/Let Him Cook/Run Demo EditMode Tests")]
        public static void RunEditMode() => Start(TestMode.EditMode);

        public static void RunPlayMode() => Start(TestMode.PlayMode);

        static void Start(TestMode mode)
        {
            if (SessionState.GetInt(ActiveMode, 0) != 0 || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Start tests in Edit Mode with no other demo run active.");
            SessionState.SetInt(ActiveMode, (int)mode);
            string assembly = mode == TestMode.EditMode ? EditAssembly : PlayAssembly;
            try
            {
                Api.Execute(new ExecutionSettings(new Filter { testMode = mode, assemblyNames = new[] { assembly } }));
            }
            catch
            {
                SessionState.EraseInt(ActiveMode);
                throw;
            }
        }

        sealed class Report : IErrorCallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                int active = SessionState.GetInt(ActiveMode, 0);
                if (active == 0) return;
                var mode = (TestMode)active;
                SessionState.EraseInt(ActiveMode);

                Directory.CreateDirectory("Logs");
                string path = Path.GetFullPath($"Logs/demo-smoke-{mode}.xml");
                TestRunnerApi.SaveResultToFile(result, path);
                string summary = $"Demo {mode}: {result.PassCount} passed, {result.FailCount} failed, " +
                    $"{result.SkipCount} skipped. Report: {path}";
                if (result.FailCount > 0 || result.PassCount == 0) Debug.LogError(summary);
                else Debug.Log(summary);
            }

            public void OnError(string message)
            {
                if (SessionState.GetInt(ActiveMode, 0) == 0) return;
                SessionState.EraseInt(ActiveMode);
                Debug.LogError($"Demo test run could not start: {message}");
            }
        }
    }
}
