using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace BaseGame.Editor
{
    public class ReleaseToolWindow : EditorWindow
    {
        private string outputLog = "";
        private bool isRunning = false;
        private Vector2 scrollPos;
        private string errorMessage = null;

        private float progress = 0f;
        private bool isInstalling = false;
        private bool isInitialized = false;

        private string projectRoot => Application.dataPath.Replace("/Assets", "");
        private string packageJsonPath => Path.Combine(projectRoot, "package.json");

        private string githubUser = "";
        private string githubRepo = "";

        private const string PrefUserKey = "ReleaseTool_GitHubUser";
        private const string PrefRepoKey = "ReleaseTool_GitHubRepo";

        [MenuItem("Tools/Release/Open Release Tool")]
        public static void ShowWindow()
        {
            GetWindow<ReleaseToolWindow>("Release Tool");
        }

        private void OnEnable()
        {
            CheckInitialization();
            githubUser = EditorPrefs.GetString(PrefUserKey, "");
            githubRepo = EditorPrefs.GetString(PrefRepoKey, "");
        }

        private void OnDisable()
        {
            EditorPrefs.SetString(PrefUserKey, githubUser);
            EditorPrefs.SetString(PrefRepoKey, githubRepo);
        }

        private void OnGUI()
        {
            GUILayout.Label("Standard Version Release Tool", EditorStyles.boldLabel);

            GUILayout.Label("GitHub настройки (используются в changelog ссылках):", EditorStyles.boldLabel);
            githubUser = EditorGUILayout.TextField("GitHub User/Org", githubUser);
            githubRepo = EditorGUILayout.TextField("GitHub Repo", githubRepo);

            if (!isInitialized)
            {
                EditorGUILayout.HelpBox("Проект не инициализирован для standard-version.", MessageType.Warning);
                if (GUILayout.Button("Инициализировать package.json + конфиг"))
                {
                    if (string.IsNullOrEmpty(githubUser) || string.IsNullOrEmpty(githubRepo))
                    {
                        errorMessage = "Пожалуйста, заполните GitHub User и Repo перед инициализацией.";
                    }
                    else
                    {
                        InitializePackageJsonAndConfig();
                    }
                }
                return;
            }

            if (isInstalling)
            {
                EditorGUILayout.HelpBox("Устанавливаем standard-version, пожалуйста подождите...", MessageType.Info);
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), progress, $"{Mathf.RoundToInt(progress * 100)}%");
                return;
            }

            if (!IsStandardVersionInstalled())
            {
                EditorGUILayout.HelpBox("Пакет standard-version не найден.", MessageType.Warning);
                if (GUILayout.Button("Установить standard-version"))
                {
                    InstallStandardVersion();
                }
                return;
            }

            if (isRunning)
            {
                EditorGUILayout.HelpBox("Процесс релиза запущен...", MessageType.Info);
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), progress, $"{Mathf.RoundToInt(progress * 100)}%");
            }

            if (!isRunning)
            {
                if (GUILayout.Button("Запустить standard-version release"))
                {
                    RunRelease();
                }
            }

            if (!string.IsNullOrEmpty(errorMessage))
            {
                EditorGUILayout.HelpBox(errorMessage, MessageType.Error);
            }

            GUILayout.Label("Вывод процесса:", EditorStyles.boldLabel);

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos, GUILayout.Height(300));
            EditorGUILayout.TextArea(outputLog, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void CheckInitialization()
        {
            isInitialized = File.Exists(packageJsonPath);
        }

        private void InitializePackageJsonAndConfig()
        {
            if (isRunning || isInstalling)
            {
                errorMessage = "Дождитесь завершения текущей операции.";
                return;
            }

            try
            {
                if (!File.Exists(packageJsonPath))
                {
                    string packageJsonContent = $@"{{
      ""name"": ""your-game-project"",
      ""version"": ""1.0.0"",
      ""description"": ""Game project with standard-version setup"",
      ""devDependencies"": {{}},
      ""scripts"": {{
        ""release"": ""standard-version""
      }},
      ""standard-version"": {{
        ""types"": [
          {{ ""type"": ""feat"", ""section"": ""✨ Features"" }},
          {{ ""type"": ""fix"", ""section"": ""🐛 Bug Fixes"" }},
          {{ ""type"": ""docs"", ""section"": ""📝 Documentation"" }},
          {{ ""type"": ""style"", ""section"": ""💄 Styles"" }},
          {{ ""type"": ""refactor"", ""section"": ""♻️ Code Refactoring"" }},
          {{ ""type"": ""perf"", ""section"": ""⚡ Performance Improvements"" }},
          {{ ""type"": ""test"", ""section"": ""✅ Tests"" }},
          {{ ""type"": ""chore"", ""section"": ""🔧 Chores"" }}
        ],
        ""commitUrlFormat"": ""https://github.com/{githubUser}/{githubRepo}/commit/{{{{hash}}}}"",
        ""compareUrlFormat"": ""https://github.com/{githubUser}/{githubRepo}/compare/{{{{previousTag}}}}...{{{{currentTag}}}}"",
        ""issueUrlFormat"": ""https://github.com/{githubUser}/{githubRepo}/issues/{{{{id}}}}""
      }}
    }}
    ";
                    File.WriteAllText(packageJsonPath, packageJsonContent);
                    Debug.Log("package.json создан");
                }
                else
                {
                    Debug.Log("package.json уже существует");
                }

                CheckInitialization();
                errorMessage = null;
            }
            catch (Exception e)
            {
                errorMessage = "Ошибка инициализации: " + e.Message;
            }
        }

        private bool IsStandardVersionInstalled()
        {
            string nodeModulesPath = Path.Combine(projectRoot, "node_modules", ".bin", "standard-version");
            if (Application.platform == RuntimePlatform.WindowsEditor)
                nodeModulesPath += ".cmd";

            return File.Exists(nodeModulesPath);
        }

        private void InstallStandardVersion()
        {
            if (isRunning || isInstalling)
            {
                errorMessage = "Дождитесь завершения текущей операции.";
                return;
            }

            isInstalling = true;
            errorMessage = null;
            progress = 0f;
            outputLog = "";

            Task.Run(() =>
            {
                var npmPath = "npm";
                if (Application.platform == RuntimePlatform.WindowsEditor)
                    npmPath = @"C:\Program Files\nodejs\npm.cmd";
                Debug.Log(RuntimePlatform.WindowsEditor);
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = npmPath,
                        Arguments = "install --save-dev standard-version",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WorkingDirectory = projectRoot
                    };

                    using (Process process = new Process())
                    {
                        process.StartInfo = psi;
                        process.OutputDataReceived += (sender, e) =>
                        {
                            if (!string.IsNullOrEmpty(e.Data))
                            {
                                AppendOutput(e.Data);
                            }
                        };
                        process.ErrorDataReceived += (sender, e) =>
                        {
                            if (!string.IsNullOrEmpty(e.Data))
                            {
                                AppendOutput("ERR: " + e.Data);
                            }
                        };

                        process.Start();

                        while (!process.HasExited)
                        {
                            progress += 0.01f;
                            if (progress > 1f) progress = 0f;
                            RepaintMainThread();
                            System.Threading.Thread.Sleep(100);
                        }
                        process.WaitForExit();

                        if (process.ExitCode != 0)
                        {
                            AppendError($"npm install завершился с ошибкой, код выхода: {process.ExitCode}");
                        }
                        else
                        {
                            AppendOutput("standard-version успешно установлен");
                        }
                    }
                }
                catch (Exception e)
                {
                    AppendError("Исключение: " + e.Message);
                }
                finally
                {
                    isInstalling = false;
                    progress = 0f;
                    RepaintMainThread();
                }
            });
        }

        private void RunRelease()
        {
            if (isRunning || isInstalling)
            {
                errorMessage = "Дождитесь завершения текущей операции.";
                return;
            }

            isRunning = true;
            errorMessage = null;
            outputLog = "";
            progress = 0f;

            Task.Run(() =>
            {
                try
                {
                    var npmPath = "npm";
                    if (Application.platform == RuntimePlatform.WindowsEditor)
                        npmPath = @"C:\Program Files\nodejs\npm.cmd";
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = npmPath,
                        Arguments = "run release",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WorkingDirectory = projectRoot
                    };

                    using (Process process = new Process())
                    {
                        process.StartInfo = psi;
                        process.OutputDataReceived += (sender, e) =>
                        {
                            if (!string.IsNullOrEmpty(e.Data))
                            {
                                AppendOutput(e.Data);
                            }
                        };
                        process.ErrorDataReceived += (sender, e) =>
                        {
                            if (!string.IsNullOrEmpty(e.Data))
                            {
                                AppendOutput("ERR: " + e.Data);
                            }
                        };

                        process.Start();

                        while (!process.HasExited)
                        {
                            progress += 0.01f;
                            if (progress > 1f) progress = 0f;
                            RepaintMainThread();
                            System.Threading.Thread.Sleep(100);
                        }
                        process.WaitForExit();

                        if (process.ExitCode != 0)
                        {
                            AppendError($"npm run release завершился с ошибкой, код выхода: {process.ExitCode}");
                        }
                        else
                        {
                            AppendOutput("Релиз успешно завершён");
                        }
                    }
                }
                catch (Exception e)
                {
                    AppendError("Исключение: " + e.Message);
                }
                finally
                {
                    isRunning = false;
                    progress = 0f;
                    RepaintMainThread();
                }
            });
        }

        private void AppendOutput(string message)
        {
            outputLog += message + "\n";
            RepaintMainThread();
        }

        private void AppendError(string message)
        {
            errorMessage = message;
            AppendOutput("ERROR: " + message);
            RepaintMainThread();
        }

        private void RepaintMainThread()
        {
            EditorApplication.delayCall += () =>
            {
                if (this != null)
                    Repaint();
            };
        }
    }
}
