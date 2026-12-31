using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;
using ClassIsland.Shared.Enums;
using StudyPageLauncher.Models;

namespace StudyPageLauncher.Services;

/// <summary>
/// 核心逻辑：
///  - 每秒检查一次 ClassIsland 当前状态与固定时间点；
///  - 进入匹配科目（默认“自习”）时打开页面；离开时按设置关闭；
///  - 到达固定时间点时打开页面（每个时间点每天只触发一次）。
/// </summary>
public sealed class StudyPageService
{
    private readonly PluginSettings _settings;
    private readonly string _configFolder;
    private readonly string _logPath;
    private readonly string _pidFilePath;

    private DispatcherTimer? _timer;
    private Process? _browserProcess;
    private bool _lastSubjectMatch;
    private readonly HashSet<string> _firedFixedKeys = new(StringComparer.Ordinal);
    private DateOnly _firedDate;

    public StudyPageService(PluginSettings settings, string configFolder)
    {
        _settings = settings;
        _configFolder = configFolder;
        _logPath = Path.Combine(configFolder, "study-page-launcher.log");
        _pidFilePath = Path.Combine(configFolder, "browser.pid");
    }

    public string LastMessage { get; private set; } = "";

    public bool IsRunning
    {
        get
        {
            try
            {
                return _browserProcess is { HasExited: false };
            }
            catch
            {
                return false;
            }
        }
    }

    public void Start()
    {
        if (_timer is not null) return;
        CleanupStaleBrowser();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
        Log("服务已启动。");
        OnTick();
    }

    public void Stop()
    {
        if (_timer is not null)
        {
            _timer.Stop();
            _timer = null;
        }
        CloseInternal("插件停止");
        Log("服务已停止。");
    }

    /// <summary>手动打开（设置页的“立即打开”按钮）。</summary>
    public void OpenNow() => LaunchInternal("手动打开", ignoreEnabled: true);

    /// <summary>手动关闭（设置页的“关闭页面”按钮）。</summary>
    public void CloseNow() => CloseInternal("手动关闭");

    private void OnTick()
    {
        try
        {
            // 清理已退出的浏览器进程对象
            if (_browserProcess is not null)
            {
                try
                {
                    if (_browserProcess.HasExited)
                    {
                        _browserProcess.Dispose();
                        _browserProcess = null;
                        TryDeletePidFile();
                    }
                }
                catch
                {
                    _browserProcess = null;
                }
            }

            if (_settings.IsEnabled)
            {
                EvaluateFixedTimes(DateTime.Now);
            }

            EvaluateSubject();
        }
        catch (Exception ex)
        {
            Log("定时检查异常：" + ex.Message);
        }
    }

    private void EvaluateSubject()
    {
        if (!_settings.IsEnabled)
        {
            _lastSubjectMatch = false;
            return;
        }

        var lessons = IAppHost.TryGetService<ILessonsService>();
        if (lessons is null) return;

        var match = IsSubjectMatch(lessons);
        if (match == _lastSubjectMatch) return;

        _lastSubjectMatch = match;

        if (match)
        {
            Log("进入匹配科目，准备打开页面。");
            LaunchInternal("自习课");
        }
        else if (_settings.CloseWhenSubjectEnds)
        {
            Log("离开匹配科目，准备关闭页面。");
            CloseInternal("离开自习课");
        }
    }

    private bool IsSubjectMatch(ILessonsService lessons)
    {
        try
        {
            if (lessons.CurrentState != TimeState.OnClass) return false;
            var subjectName = lessons.CurrentSubject?.Name;
            if (string.IsNullOrWhiteSpace(subjectName)) return false;

            foreach (var keyword in _settings.OpenSubjects)
            {
                var k = keyword?.Trim();
                if (!string.IsNullOrEmpty(k)
                    && subjectName.Contains(k, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch (Exception ex)
        {
            Log("读取课程状态异常：" + ex.Message);
        }
        return false;
    }

    private void EvaluateFixedTimes(DateTime now)
    {
        var date = DateOnly.FromDateTime(now);
        if (date != _firedDate)
        {
            _firedDate = date;
            _firedFixedKeys.Clear();
        }

        var current = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        var configured = false;
        foreach (var raw in _settings.FixedTimes)
        {
            if (TryNormalizeTime(raw, out var normalized) && normalized == current)
            {
                configured = true;
                break;
            }
        }
        if (!configured) return;

        var key = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + current;
        if (!_firedFixedKeys.Add(key)) return;

        Log("到达固定时间点 " + current + "。");
        LaunchInternal("固定时间 " + current);
    }

    private void LaunchInternal(string reason, bool ignoreEnabled = false)
    {
        if (!ignoreEnabled && !_settings.IsEnabled) return;

        if (IsRunning)
        {
            Log($"{reason}：页面已在运行，跳过重复打开。");
            return;
        }

        var process = BrowserLauncher.Start(_settings, _configFolder, out var error);
        if (process is null)
        {
            Log($"{reason}：打开失败 - {error}");
            return;
        }

        _browserProcess = process;
        WritePidFile(process);
        Log($"{reason}：已打开页面（浏览器 PID {process.Id}）。");
    }

    private void CloseInternal(string reason)
    {
        var process = _browserProcess;
        _browserProcess = null;
        if (process is null)
        {
            Log($"{reason}：没有本插件打开的页面。");
            return;
        }

        try
        {
            var exited = false;
            try { exited = process.HasExited; } catch { }
            if (!exited)
            {
                try { process.CloseMainWindow(); } catch { }
                if (!process.WaitForExit(800))
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                }
            }
            process.Dispose();
            TryDeletePidFile();
            Log($"{reason}：已关闭页面。");
        }
        catch (Exception ex)
        {
            Log($"{reason}：关闭失败 - {ex.Message}");
        }
    }

    private void WritePidFile(Process process)
    {
        try
        {
            var startTicks = process.StartTime.Ticks;
            File.WriteAllText(_pidFilePath, process.Id + Environment.NewLine + startTicks);
        }
        catch
        {
            // 记录 PID 失败不影响功能
        }
    }

    private void TryDeletePidFile()
    {
        try
        {
            if (File.Exists(_pidFilePath)) File.Delete(_pidFilePath);
        }
        catch
        {
        }
    }

    /// <summary>
    /// 上次 ClassIsland 被强杀时，可能还残留本插件打开的全屏浏览器。
    /// 启动时根据记录的 PID + 启动时间清理它，避免多个全屏窗口堆叠。
    /// </summary>
    private void CleanupStaleBrowser()
    {
        try
        {
            if (!File.Exists(_pidFilePath)) return;
            var lines = File.ReadAllLines(_pidFilePath);
            if (lines.Length >= 2
                && int.TryParse(lines[0].Trim(), out var pid)
                && long.TryParse(lines[1].Trim(), out var startTicks))
            {
                try
                {
                    using var process = Process.GetProcessById(pid);
                    if (process.StartTime.Ticks == startTicks)
                    {
                        Log($"发现上次残留的浏览器进程（PID {pid}），正在清理。");
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (ArgumentException)
                {
                    // 进程已不存在
                }
            }
        }
        catch (Exception ex)
        {
            Log("清理残留浏览器失败：" + ex.Message);
        }
        finally
        {
            TryDeletePidFile();
        }
    }

    public static bool TryNormalizeTime(string? input, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(input)) return false;
        var text = input.Trim();
        foreach (var format in new[] { "HH:mm", "H:mm" })
        {
            if (TimeOnly.TryParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                normalized = time.ToString("HH:mm", CultureInfo.InvariantCulture);
                return true;
            }
        }
        return false;
    }

    private void Log(string message)
    {
        LastMessage = message;
        try
        {
            var dir = Path.GetDirectoryName(_logPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.AppendAllText(_logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }
        catch
        {
            // 写日志失败不影响功能
        }
    }
}
