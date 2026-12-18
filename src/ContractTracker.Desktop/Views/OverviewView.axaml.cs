using Avalonia.Controls;
using Avalonia.Input;
using ContractTracker.Desktop.ViewModels;

namespace ContractTracker.Desktop.Views;

public partial class OverviewView : UserControl
{
    public OverviewView()
    {
        InitializeComponent();
    }

    private void OnContractDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: IContractLink link } && DataContext is MainViewModel viewModel)
        {
            viewModel.OpenContractFromOverview(link.ContractId);
            e.Handled = true;
        }
    }
}
