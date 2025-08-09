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
        private string _outputLog = "";
    private bool _isRunning = false;
    private Vector2 _scrollPos;
    private string _errorMessage = null;

    private float _progress = 0f;
    private bool _isInstalling = false;
    private bool _isInitialized = false;

    private string _projectRoot => Application.dataPath.Replace("/Assets", "");
    private string _packageJsonPath => Path.Combine(_projectRoot, "package.json");

    private string _githubUser = "";
    private string _githubRepo = "";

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
        _githubUser = EditorPrefs.GetString(PrefUserKey, "");
        _githubRepo = EditorPrefs.GetString(PrefRepoKey, "");
    }

    private void OnDisable()
    {
        EditorPrefs.SetString(PrefUserKey, _githubUser);
        EditorPrefs.SetString(PrefRepoKey, _githubRepo);
    }

    private void OnGUI()
    {
        GUILayout.Label("Standard Version Release Tool", EditorStyles.boldLabel);

        GUILayout.Label("GitHub настройки (используются в changelog ссылках):", EditorStyles.boldLabel);
        _githubUser = EditorGUILayout.TextField("GitHub User/Org", _githubUser);
        _githubRepo = EditorGUILayout.TextField("GitHub Repo", _githubRepo);

        if (!_isInitialized)
        {
            EditorGUILayout.HelpBox("Проект не инициализирован для standard-version.", MessageType.Warning);
            if (GUILayout.Button("Инициализировать package.json + конфиг"))
            {
                if (string.IsNullOrEmpty(_githubUser) || string.IsNullOrEmpty(_githubRepo))
                {
                    _errorMessage = "Пожалуйста, заполните GitHub User и Repo перед инициализацией.";
                }
                else
                {
                    InitializePackageJsonAndConfig();
                }
            }
            return;
        }

        if (_isInstalling)
        {
            EditorGUILayout.HelpBox("Устанавливаем standard-version, пожалуйста подождите...", MessageType.Info);
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), _progress, $"{Mathf.RoundToInt(_progress * 100)}%");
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

        if (_isRunning)
        {
            EditorGUILayout.HelpBox("Процесс релиза запущен...", MessageType.Info);
            EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), _progress, $"{Mathf.RoundToInt(_progress * 100)}%");
        }

        if (!_isRunning)
        {
            if (GUILayout.Button("Запустить standard-version release"))
            {
                RunRelease();
            }
        }

        if (!string.IsNullOrEmpty(_errorMessage))
        {
            EditorGUILayout.HelpBox(_errorMessage, MessageType.Error);
        }

        GUILayout.Label("Вывод процесса:", EditorStyles.boldLabel);

        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.Height(300));
        EditorGUILayout.TextArea(_outputLog, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void CheckInitialization()
    {
        _isInitialized = File.Exists(_packageJsonPath);
    }

    private void InitializePackageJsonAndConfig()
    {
        if (_isRunning || _isInstalling)
        {
            _errorMessage = "Дождитесь завершения текущей операции.";
            return;
        }

        try
        {
            if (!File.Exists(_packageJsonPath))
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
    ""commitUrlFormat"": ""https://github.com/{_githubUser}/{_githubRepo}/commit/{{{{hash}}}}"",
    ""compareUrlFormat"": ""https://github.com/{_githubUser}/{_githubRepo}/compare/{{{{previousTag}}}}...{{{{currentTag}}}}"",
    ""issueUrlFormat"": ""https://github.com/{_githubUser}/{_githubRepo}/issues/{{{{id}}}}""
  }}
}}
";
                File.WriteAllText(_packageJsonPath, packageJsonContent);
                Debug.Log("package.json создан");
            }
            else
            {
                Debug.Log("package.json уже существует");
            }

            CheckInitialization();
            _errorMessage = null;
        }
        catch (Exception e)
        {
            _errorMessage = "Ошибка инициализации: " + e.Message;
        }
    }

    private bool IsStandardVersionInstalled()
    {
        string nodeModulesPath = Path.Combine(_projectRoot, "node_modules", ".bin", "standard-version");
        if (Application.platform == RuntimePlatform.WindowsEditor)
            nodeModulesPath += ".cmd";

        return File.Exists(nodeModulesPath);
    }

    private void InstallStandardVersion()
    {
        if (_isRunning || _isInstalling)
        {
            _errorMessage = "Дождитесь завершения текущей операции.";
            return;
        }

        _isInstalling = true;
        _errorMessage = null;
        _progress = 0f;
        _outputLog = "";

        Task.Run(() =>
        {
            try
            {
                string npmPath = "npm";
                if (Application.platform == RuntimePlatform.WindowsEditor)
                {
                    // Если у тебя другой путь — поправь здесь
                    npmPath = @"C:\Program Files\nodejs\npm.cmd";
                }

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = npmPath,
                    Arguments = "install --save-dev standard-version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = _projectRoot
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
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    while (!process.HasExited)
                    {
                        _progress += 0.01f;
                        if (_progress > 1f) _progress = 0f;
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
                _isInstalling = false;
                _progress = 0f;
                RepaintMainThread();
            }
        });
    }

    private void RunRelease()
    {
        if (_isRunning || _isInstalling)
        {
            _errorMessage = "Дождитесь завершения текущей операции.";
            return;
        }

        _isRunning = true;
        _errorMessage = null;
        _outputLog = "";
        _progress = 0f;

        Task.Run(() =>
        {
            try
            {
                string npmPath = "npm";
                if (Application.platform == RuntimePlatform.WindowsEditor)
                {
                    // Если у тебя другой путь — поправь здесь
                    npmPath = @"C:\Program Files\nodejs\npm.cmd";
                }

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = npmPath,
                    Arguments = "run release",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = _projectRoot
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
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    while (!process.HasExited)
                    {
                        _progress += 0.01f;
                        if (_progress > 1f) _progress = 0f;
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
                _isRunning = false;
                _progress = 0f;
                RepaintMainThread();
            }
        });
    }

    private void AppendOutput(string message)
    {
        _outputLog += message + "\n";
        RepaintMainThread();
    }

    private void AppendError(string message)
    {
        _errorMessage = message;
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
