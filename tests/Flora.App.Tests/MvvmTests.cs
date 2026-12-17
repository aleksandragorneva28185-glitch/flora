using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>Каркас МВВМ: ViewModelBase и RelayCommand.</summary>
public class MvvmTests
{
    private sealed class TestViewModel : ViewModelBase
    {
        private string _name = string.Empty;

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        public void RaiseName() => RaisePropertyChanged(nameof(Name));
    }

    [Fact]
    public void SetProperty_RaisesPropertyChanged_WithPropertyName()
    {
        var viewModel = new TestViewModel();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.Name = "Роза";

        Assert.Equal("Роза", viewModel.Name);
        Assert.Equal(new[] { nameof(TestViewModel.Name) }, changed);
    }

    [Fact]
    public void SetProperty_SameValue_DoesNotRaise()
    {
        var viewModel = new TestViewModel { Name = "Роза" };
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.Name = "Роза";

        Assert.Empty(changed);
    }

    [Fact]
    public void RaisePropertyChanged_NotifiesComputedProperty()
    {
        var viewModel = new TestViewModel();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.RaiseName();

        Assert.Equal(new[] { nameof(TestViewModel.Name) }, changed);
    }

    [Fact]
    public void RelayCommand_Execute_CallsAction()
    {
        int calls = 0;
        var command = new RelayCommand(() => calls++);

        command.Execute(null);

        Assert.Equal(1, calls);
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void RelayCommand_CanExecute_FollowsPredicate()
    {
        bool allowed = false;
        var command = new RelayCommand(() => { }, () => allowed);

        Assert.False(command.CanExecute(null));
        allowed = true;
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void RelayCommand_RaiseCanExecuteChanged_RaisesEvent()
    {
        var command = new RelayCommand(_ => { }, _ => false);
        int raised = 0;
        command.CanExecuteChanged += (_, _) => raised++;

        command.RaiseCanExecuteChanged();

        Assert.Equal(1, raised);
    }

    [Fact]
    public void RelayCommand_WithParameter_PassesParameter()
    {
        object? received = null;
        var command = new RelayCommand(p => received = p);

        command.Execute(42);

        Assert.Equal(42, received);
    }
}
