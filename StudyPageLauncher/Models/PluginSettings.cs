using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace StudyPageLauncher.Models;

/// <summary>
/// 插件设置。
/// </summary>
public sealed class PluginSettings : INotifyPropertyChanged
{
    public const string DefaultUrl = "https://tudouzhuzibing.cn/study/?pjzx&dark";
    public const string ModeAppFullscreen = "app-fullscreen";
    public const string ModeKiosk = "kiosk";

    private bool _isEnabled = true;
    private string _url = DefaultUrl;
    private bool _closeWhenSubjectEnds = true;
    private string _fullscreenMode = ModeAppFullscreen;
    private string _browserPath = "";
    private ObservableCollection<string> _openSubjects = new() { "自习" };
    private ObservableCollection<string> _fixedTimes = new();

    public PluginSettings()
    {
        _openSubjects.CollectionChanged += OnListChanged;
        _fixedTimes.CollectionChanged += OnListChanged;
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set { if (_isEnabled != value) { _isEnabled = value; OnPropertyChanged(); } }
    }

    public string Url
    {
        get => _url;
        set { if (_url != value) { _url = value ?? ""; OnPropertyChanged(); } }
    }

    /// <summary>科目名包含其中任意关键词即视为匹配（不区分大小写）。</summary>
    public ObservableCollection<string> OpenSubjects
    {
        get => _openSubjects;
        set
        {
            if (value is null || ReferenceEquals(_openSubjects, value)) return;
            _openSubjects.CollectionChanged -= OnListChanged;
            _openSubjects = value;
            _openSubjects.CollectionChanged += OnListChanged;
            OnPropertyChanged();
        }
    }

    /// <summary>每天触发打开的固定时间点，格式 HH:mm。</summary>
    public ObservableCollection<string> FixedTimes
    {
        get => _fixedTimes;
        set
        {
            if (value is null || ReferenceEquals(_fixedTimes, value)) return;
            _fixedTimes.CollectionChanged -= OnListChanged;
            _fixedTimes = value;
            _fixedTimes.CollectionChanged += OnListChanged;
            OnPropertyChanged();
        }
    }

    /// <summary>离开匹配的科目时是否关闭本插件打开的页面。</summary>
    public bool CloseWhenSubjectEnds
    {
        get => _closeWhenSubjectEnds;
        set { if (_closeWhenSubjectEnds != value) { _closeWhenSubjectEnds = value; OnPropertyChanged(); } }
    }

    /// <summary>app-fullscreen（Edge/Chrome 应用全屏）或 kiosk（Kiosk 全屏）。</summary>
    public string FullscreenMode
    {
        get => _fullscreenMode;
        set { if (_fullscreenMode != value) { _fullscreenMode = value ?? ModeAppFullscreen; OnPropertyChanged(); } }
    }

    /// <summary>浏览器路径。留空自动检测 Edge / Chrome。</summary>
    public string BrowserPath
    {
        get => _browserPath;
        set { if (_browserPath != value) { _browserPath = value ?? ""; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event NotifyCollectionChangedEventHandler? ListsChanged;

    private void OnListChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        ListsChanged?.Invoke(this, e);

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
