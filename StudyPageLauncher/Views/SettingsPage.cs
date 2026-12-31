using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using StudyPageLauncher.Models;
using StudyPageLauncher.Services;

namespace StudyPageLauncher.Views;

[SettingsPageInfo("icc.study-page-launcher.settings", "自习课自动打开学习页")]
public sealed class SettingsPage : SettingsPageBase
{
    private readonly PluginSettings _settings;
    private readonly StudyPageService _service;
    private readonly TextBlock _statusText;

    public SettingsPage(PluginSettings settings, StudyPageService service)
    {
        _settings = settings;
        _service = service;
        _statusText = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "就绪。" };

        var root = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(16)
        };

        root.Children.Add(new TextBlock
        {
            Text = "当 ClassIsland 正在上“自习”课，或到达设置的固定时间点时，自动用 Edge/Chrome 以全屏方式打开指定网址。\n" +
                   "离开匹配科目时可按设置自动关闭页面（只关闭本插件打开的独立浏览器窗口，不影响你平时用的浏览器）。",
            TextWrapping = TextWrapping.Wrap
        });

        // 启用开关
        var enableSwitch = new ToggleSwitch { IsChecked = settings.IsEnabled };
        enableSwitch.IsCheckedChanged += (_, _) =>
        {
            settings.IsEnabled = enableSwitch.IsChecked == true;
            _statusText.Text = settings.IsEnabled ? "已启用自动打开。" : "已停用自动打开（手动按钮仍可用）。";
        };
        root.Children.Add(Row("启用自动打开", enableSwitch));
        // 网址
        root.Children.Add(SectionLabel("目标网址"));
        var urlBox = new TextBox
        {
            Text = settings.Url,
            Watermark = PluginSettings.DefaultUrl
        };
        urlBox.TextChanged += (_, _) => settings.Url = urlBox.Text ?? "";
        root.Children.Add(urlBox);
        root.Children.Add(new TextBlock
        {
            Text = "默认：https://tudouzhuzibing.cn/study/?pjzx&dark",
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap
        });

        // 科目
        root.Children.Add(SectionLabel("匹配的科目（科目名包含关键词即触发，默认“自习”）"));
        root.Children.Add(BuildList(settings.OpenSubjects));
        var subjectInput = new TextBox { Watermark = "输入科目名关键词，例如：自习" };
        var subjectAdd = new Button { Content = "添加" };
        subjectAdd.Click += (_, _) =>
        {
            var text = subjectInput.Text?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            if (!settings.OpenSubjects.Contains(text))
                settings.OpenSubjects.Add(text);
            subjectInput.Text = "";
        };
        root.Children.Add(InputRow(subjectInput, subjectAdd));

        // 固定时间点
        root.Children.Add(SectionLabel("固定时间点（每天到达该时间自动打开，格式 HH:mm，例如 19:00）"));
        root.Children.Add(BuildList(settings.FixedTimes));
        var timeInput = new TextBox { Watermark = "例如：19:00" };
        var timeAdd = new Button { Content = "添加" };
        timeAdd.Click += (_, _) =>
        {
            if (!StudyPageService.TryNormalizeTime(timeInput.Text, out var normalized))
            {
                _statusText.Text = "时间格式不正确，请填写 HH:mm，例如 19:00。";
                return;
            }
            if (!settings.FixedTimes.Contains(normalized))
                settings.FixedTimes.Add(normalized);
            timeInput.Text = "";
            _statusText.Text = "已添加固定时间点 " + normalized;
        };
        root.Children.Add(InputRow(timeInput, timeAdd));

        // 离开科目关闭
        var closeSwitch = new ToggleSwitch { IsChecked = settings.CloseWhenSubjectEnds };
        closeSwitch.IsCheckedChanged += (_, _) =>
            settings.CloseWhenSubjectEnds = closeSwitch.IsChecked == true;
        root.Children.Add(Row("离开匹配科目时自动关闭页面", closeSwitch));
        root.Children.Add(new TextBlock
        {
            Text = "固定时间点触发的页面不会因为课程变化而关闭；科目触发的页面在离开该科目后关闭。",
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap
        });

        // 全屏方式
        root.Children.Add(SectionLabel("全屏方式"));
        var kioskSwitch = new ToggleSwitch
        {
            IsChecked = settings.FullscreenMode == PluginSettings.ModeKiosk
        };
        kioskSwitch.IsCheckedChanged += (_, _) =>
            settings.FullscreenMode = kioskSwitch.IsChecked == true
                ? PluginSettings.ModeKiosk
                : PluginSettings.ModeAppFullscreen;
        root.Children.Add(Row("启用 Kiosk 全屏（关闭则使用应用全屏）", kioskSwitch));
        root.Children.Add(new TextBlock
        {
            Text = "关闭（推荐）：Edge/Chrome --app --start-fullscreen，保留最小窗口框架，可用 Alt+F4 关闭。\n" +
                   "打开：--kiosk 无地址栏全屏，可用 Alt+F4 关闭。",
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap
        });

        // 浏览器路径
        root.Children.Add(SectionLabel("浏览器路径（留空自动检测 Edge / Chrome）"));
        var browserBox = new TextBox
        {
            Text = settings.BrowserPath,
            Watermark = "留空自动检测，或填写 msedge.exe / chrome.exe 的完整路径"
        };
        browserBox.TextChanged += (_, _) => settings.BrowserPath = browserBox.Text ?? "";
        root.Children.Add(browserBox);

        // 手动测试按钮
        var openBtn = new Button { Content = "立即打开（全屏）" };
        openBtn.Click += (_, _) =>
        {
            _service.OpenNow();
            _statusText.Text = _service.LastMessage;
        };
        var closeBtn = new Button { Content = "关闭页面" };
        closeBtn.Click += (_, _) =>
        {
            _service.CloseNow();
            _statusText.Text = _service.LastMessage;
        };
        root.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { openBtn, closeBtn }
        });

        root.Children.Add(_statusText);
        root.Children.Add(new TextBlock
        {
            Text = "提示：全屏页面可用 Alt+F4 关闭；也可以在本页点击“关闭页面”。修改设置后将在下一次打开时生效。",
            Opacity = 0.75,
            TextWrapping = TextWrapping.Wrap
        });

        Content = new ScrollViewer { Content = root };
    }

    private static TextBlock SectionLabel(string text) => new()
    {
        Text = text,
        FontWeight = Avalonia.Media.FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap
    };

    private static StackPanel Row(string label, Control control) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        Children =
        {
            new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center },
            control
        }
    };

    private static Grid InputRow(Control input, Control button)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(input, 0);
        Grid.SetColumn(button, 1);
        button.Margin = new Thickness(8, 0, 0, 0);
        grid.Children.Add(input);
        grid.Children.Add(button);
        return grid;
    }

    private static ListBox BuildList(ObservableCollection<string> source)
    {
        var list = new ListBox
        {
            ItemsSource = source,
            Height = 110,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        list.ItemTemplate = new FuncDataTemplate<object>((_, _) =>
        {
            var row = new DockPanel { Margin = new Thickness(0, 2) };
            var name = new TextBlock
            {
                [!TextBlock.TextProperty] = new Binding("."),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                TextWrapping = TextWrapping.Wrap
            };
            var remove = new Button { Content = "删除" };
            remove.Click += (_, _) =>
            {
                if (row.DataContext is string s)
                    source.Remove(s);
            };
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(name);
            row.Children.Add(remove);
            return row;
        });
        return list;
    }
}
