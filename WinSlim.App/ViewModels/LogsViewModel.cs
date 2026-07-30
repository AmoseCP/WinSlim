using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace WinSlim.App.ViewModels;

public partial class LogsViewModel : ObservableObject, IRefreshable
{
    public ObservableCollection<string> LogFiles { get; } = new();

    [ObservableProperty]
    private string? _selectedLogFile;

    [ObservableProperty]
    private string _content = "";

    partial void OnSelectedLogFileChanged(string? value) =>
        Content = value is null ? "" : AppServices.Log.ReadLogFile(value);

    [RelayCommand]
    public void Refresh()
    {
        var previous = SelectedLogFile;
        LogFiles.Clear();
        foreach (var file in AppServices.Log.GetLogFiles())
            LogFiles.Add(file);
        SelectedLogFile = LogFiles.Contains(previous ?? "") ? previous : LogFiles.FirstOrDefault();
        // 重新选中同一个文件也要刷新内容
        if (SelectedLogFile is not null)
            Content = AppServices.Log.ReadLogFile(SelectedLogFile);
    }
}
