using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using StudyPageLauncher.Models;

namespace StudyPageLauncher.Services;

/// <summary>
/// 启动 / 关闭 Edge / Chrome，并让页面全屏显示。
/// 使用独立的浏览器配置目录（BrowserProfile），既不影响日常浏览器，
/// 也能保证关闭时只关闭本插件打开的窗口。
/// </summary>
public static class BrowserLauncher
{
    public static string? ResolveBrowser(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured.Trim()))
            return configured.Trim();

        var candidates = new List<string>();
        void Add(params string[] parts)
        {
            if (parts.Any(string.IsNullOrEmpty)) return;
            candidates.Add(Path.Combine(parts));
        }

        foreach (var root in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
                 })
        {
            if (string.IsNullOrEmpty(root)) continue;
            Add(root, "Microsoft", "Edge", "Application", "msedge.exe");
            Add(root, "Google", "Chrome", "Application", "chrome.exe");
        }
        Add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Google", "Chrome", "Application", "chrome.exe");

        // 注册表 App Paths（部分非默认安装路径）
        foreach (var keyPath in new[]
                 {
                     @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe",
                     @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe"
                 })
        {
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using var key = hive.OpenSubKey(keyPath);
                    if (key?.GetValue("") is string value && !string.IsNullOrWhiteSpace(value) && File.Exists(value))
                        candidates.Add(value);
                }
                catch
                {
                    // 无权限等情况忽略
                }
            }
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    public static bool IsValidUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    public static Process? Start(PluginSettings settings, string pluginConfigFolder, out string? error)
    {
        error = null;

        if (!IsValidUrl(settings.Url))
        {
            error = "网址无效（需要以 http:// 或 https:// 开头）。";
            return null;
        }

        var browser = ResolveBrowser(settings.BrowserPath);
        if (browser is null)
        {
            error = "未找到 Edge 或 Chrome，无法全屏打开。请在设置中手动填写浏览器路径。";
            return null;
        }

        var profileDir = Path.Combine(pluginConfigFolder, "BrowserProfile");
        Directory.CreateDirectory(profileDir);

        var psi = new ProcessStartInfo
        {
            FileName = browser,
            UseShellExecute = false,
            CreateNoWindow = false,
            WorkingDirectory = pluginConfigFolder
        };

        var url = settings.Url.Trim();
        if (string.Equals(settings.FullscreenMode, PluginSettings.ModeKiosk, StringComparison.OrdinalIgnoreCase))
        {
            psi.ArgumentList.Add("--kiosk");
            psi.ArgumentList.Add(url);
        }
        else
        {
            psi.ArgumentList.Add("--app=" + url);
            psi.ArgumentList.Add("--start-fullscreen");
        }

        psi.ArgumentList.Add("--user-data-dir=" + profileDir);
        psi.ArgumentList.Add("--no-first-run");
        psi.ArgumentList.Add("--no-default-browser-check");
        psi.ArgumentList.Add("--disable-features=TranslateUI");

        try
        {
            var process = Process.Start(psi);
            if (process is null)
            {
                error = "启动浏览器失败（进程未创建）。";
            }
            return process;
        }
        catch (Exception ex)
        {
            error = "启动浏览器失败：" + ex.Message;
            return null;
        }
    }
}
