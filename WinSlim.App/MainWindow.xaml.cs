using System.Windows;
using WinSlim.App.ViewModels;

namespace WinSlim.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
