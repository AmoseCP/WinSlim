using System.Windows;
using System.Windows.Controls;
using WinSlim.App.Controls;
using WinSlim.App.ViewModels;
using WinSlim.Core.Analysis;

namespace WinSlim.App.Views;

public partial class AnalyzerView : UserControl
{
    public AnalyzerView()
    {
        InitializeComponent();
        TreeMap.ItemActivated += TreeMap_ItemActivated;
    }

    private AnalyzerViewModel? Vm => DataContext as AnalyzerViewModel;

    private void FolderTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is FolderNode node)
            Vm?.ShowTreeMapFor(node);
    }

    private void TreeMap_ItemActivated(object? sender, TreeMapItem item)
    {
        // 双击 TreeMap 矩形下钻到对应文件夹
        if (item.Tag is FolderNode node && node.Children.Count > 0)
            Vm?.ShowTreeMapFor(node);
    }
}
