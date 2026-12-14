using System.ComponentModel;
using System.Windows;

using LeonidaEditor.ViewModels;
using LeonidaEditor.Views;

namespace LeonidaEditor;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm = new();
    private readonly Dictionary<Page, FrameworkElement> _pages = [];
    private FeaturePageViewModel? _shownFeature;
    private bool _closing;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.PropertyChanged += OnViewModelChanged;
        ShowPage(_vm.CurrentPage);
        Loaded += async (_, _) => await _vm.StartAsync();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.CurrentPage):
                ShowPage(_vm.CurrentPage);
                break;
            case nameof(MainViewModel.MessageKind):
            case nameof(MainViewModel.Message):
                UpdateMessageLook();
                break;
            case nameof(MainViewModel.EngineStatus):
                StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,
                    _vm.Ready ? "SystemFillColorSuccessBrush" : _vm.StartError is null ? "SystemFillColorCautionBrush" : "SystemFillColorCriticalBrush");
                break;
        }
    }

    private void ShowPage(Page page)
    {
        if (!_pages.TryGetValue(page, out var view))
        {
            // Built once and kept, so a page keeps its scroll position and choices between visits.
            view = page switch
            {
                Page.Home => new HomeView { DataContext = _vm },
                Page.Ps5 => new Ps5View { DataContext = _vm.Ps5 },
                Page.Xbox => new XboxView { DataContext = _vm.Xbox },
                Page.Saves => new SavesView { DataContext = _vm.Saves },
                Page.Weapons => new WeaponsView { DataContext = _vm.Weapons },
                Page.Garage => new GarageView { DataContext = _vm.Garage },
                Page.Teleport => new TeleportView { DataContext = _vm.Teleport },
                Page.Player => new PlayerView { DataContext = _vm.Player },
                Page.Cheats => new CheatsView { DataContext = _vm.Cheats },
                Page.Progress => new ProgressView { DataContext = _vm.Progress },
                Page.Settings => new SettingsView { DataContext = _vm.Settings },
                _ => throw new ArgumentOutOfRangeException(nameof(page)),
            };
            _pages[page] = view;
        }
        PageHost.Content = view;

        // Edit pages read the current save's data when they're shown.
        _shownFeature?.Hidden();
        _shownFeature = view.DataContext as FeaturePageViewModel;
        if (_shownFeature is { } feature)
        {
            _ = feature.ShownAsync();
        }
    }

    private void UpdateMessageLook()
    {
        var (glyph, background, icon) = _vm.MessageKind switch
        {
            MessageKind.Success => ("", "SystemFillColorSuccessBackgroundBrush", "SystemFillColorSuccessBrush"),
            MessageKind.Warning => ("", "SystemFillColorCautionBackgroundBrush", "SystemFillColorCautionBrush"),
            MessageKind.Error => ("", "SystemFillColorCriticalBackgroundBrush", "SystemFillColorCriticalBrush"),
            _ => ("", "SystemFillColorAttentionBackgroundBrush", "AccentFillColorDefaultBrush"),
        };
        MessageIcon.Text = glyph;
        MessageBorder.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, background);
        MessageIcon.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, icon);
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_closing)
        {
            return;
        }

        if (_vm.State?.JobRunning == true)
        {
            var answer = MessageBox.Show(this,
                "A transfer is still running. Closing now stops it, and the save on your console may be left as it was before the transfer.\n\nClose anyway?",
                "Close Leonida Editor",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        // Stop the engine cleanly before the window goes.
        e.Cancel = true;
        _closing = true;
        IsEnabled = false;
        try
        {
            foreach (var page in _pages.Values.OfType<IDisposable>())
            {
                page.Dispose();
            }
            await _vm.DisposeAsync();
        }
        finally
        {
            // Bug fix: an error while stopping the engine left a disabled window that wouldn't close.
            Close();
        }
    }
}
