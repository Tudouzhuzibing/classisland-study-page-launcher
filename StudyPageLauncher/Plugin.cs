using System.IO;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StudyPageLauncher.Models;
using StudyPageLauncher.Services;
using StudyPageLauncher.Views;

namespace StudyPageLauncher;

[PluginEntrance]
public class Plugin : PluginBase
{
    public PluginSettings Settings { get; private set; } = new();

    private string SettingsPath => Path.Combine(PluginConfigFolder, "Settings.json");

    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        Settings = LoadSettings();
        services.AddSingleton(Settings);
        services.AddSingleton(sp => new StudyPageService(sp.GetRequiredService<PluginSettings>(), PluginConfigFolder));
        services.AddSettingsPage<SettingsPage>();

        var app = AppBase.Current;
        if (app is not null)
        {
            app.AppStarted += (_, _) =>
            {
                var service = IAppHost.TryGetService<StudyPageService>();
                service?.Start();
            };
            app.AppStopping += (_, _) =>
            {
                var service = IAppHost.TryGetService<StudyPageService>();
                service?.Stop();
            };
        }
        else
        {
            // 极端回退：稍后在 UI 线程启动
            _ = Task.Run(async () =>
            {
                await Task.Delay(2000);
                Dispatcher.UIThread.Post(() =>
                {
                    var service = IAppHost.TryGetService<StudyPageService>();
                    service?.Start();
                });
            });
        }
    }

    private PluginSettings LoadSettings()
    {
        var loaded = ConfigureFileHelper.LoadConfig<PluginSettings>(SettingsPath);

        if (string.IsNullOrWhiteSpace(loaded.Url))
            loaded.Url = PluginSettings.DefaultUrl;
        if (loaded.FullscreenMode is not (PluginSettings.ModeAppFullscreen or PluginSettings.ModeKiosk))
            loaded.FullscreenMode = PluginSettings.ModeAppFullscreen;

        void Save()
        {
            try
            {
                ConfigureFileHelper.SaveConfig(SettingsPath, loaded);
            }
            catch
            {
                // 保存失败不崩溃
            }
        }

        loaded.PropertyChanged += (_, _) => Save();
        loaded.ListsChanged += (_, _) => Save();
        return loaded;
    }
}
