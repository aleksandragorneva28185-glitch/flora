using Flora.App.Presentation;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт каркаса МВВМ: SetProperty возвращает результат изменения,
/// RelayCommand исполняет действие и проверяет доступность предикатом.
/// </summary>
public class MvvmContractTests
{
    private sealed class ProbeViewModel : ViewModelBase
    {
        private string _value = string.Empty;

        public string Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }

        public bool TrySetValue(string value) =>
            SetProperty(ref _value, value, nameof(Value));

        public void Notify(string propertyName) => RaisePropertyChanged(propertyName);
    }

    [Fact]
    public void ViewModelBase_SetProperty_NewValue_ReturnsTrueAndRaisesPropertyName()
    {
        var viewModel = new ProbeViewModel();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        bool result = viewModel.TrySetValue("Роза");

        Assert.True(result);
        Assert.Equal("Роза", viewModel.Value);
        Assert.Equal(new[] { nameof(ProbeViewModel.Value) }, changed);
    }

    [Fact]
    public void ViewModelBase_SetProperty_SameValue_ReturnsFalseAndDoesNotRaise()
    {
        var viewModel = new ProbeViewModel { Value = "Роза" };
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        bool result = viewModel.TrySetValue("Роза");

        Assert.False(result);
        Assert.Equal("Роза", viewModel.Value);
        Assert.Empty(changed);
    }

    [Fact]
    public void ViewModelBase_RaisePropertyChanged_ExplicitName_RaisesEvent()
    {
        var viewModel = new ProbeViewModel();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.Notify(nameof(ProbeViewModel.Value));

        Assert.Equal(new[] { nameof(ProbeViewModel.Value) }, changed);
    }

    [Fact]
    public void RelayCommand_WithoutParameter_ExecuteCallsAction_AndCanExecuteIsTrueByDefault()
    {
        int calls = 0;
        var command = new RelayCommand(() => calls++);

        Assert.True(command.CanExecute(null));
        Assert.True(command.CanExecute(new object()));
        command.Execute(null);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void RelayCommand_WithParameter_ExecutePassesParameter()
    {
        object? received = null;
        var command = new RelayCommand(p => received = p);

        command.Execute(42);

        Assert.Equal(42, received);

        command.Execute("Роза");
        Assert.Equal("Роза", received);
    }

    [Fact]
    public void RelayCommand_CanExecute_NoParameterPredicate_ReflectsStateChange()
    {
        bool allowed = false;
        var command = new RelayCommand(() => { }, () => allowed);

        Assert.False(command.CanExecute(null));

        allowed = true;

        // Без подписки на CommandManager: CanExecute читает предикат при вызове.
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void RelayCommand_CanExecute_WithParameterPredicate_ReceivesParameter()
    {
        var command = new RelayCommand(_ => { }, p => p is int number && number > 0);

        Assert.True(command.CanExecute(5));
        Assert.False(command.CanExecute(0));
        Assert.False(command.CanExecute(-1));
        Assert.False(command.CanExecute(null));
    }

    [Fact]
    public void RelayCommand_RaiseCanExecuteChanged_RaisesEventWithSenderAndEmptyArgs()
    {
        var command = new RelayCommand(_ => { }, _ => false);
        int raised = 0;
        object? sender = null;
        EventArgs? args = null;
        command.CanExecuteChanged += (s, e) =>
        {
            raised++;
            sender = s;
            args = e;
        };

        command.RaiseCanExecuteChanged();

        Assert.Equal(1, raised);
        Assert.Same(command, sender);
        Assert.Same(EventArgs.Empty, args);
    }
}
