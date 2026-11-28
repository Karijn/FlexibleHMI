using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace CommunicationManager.UI;

/// <summary>Displays incoming and outgoing communication messages.</summary>
public partial class CommunicationLogView : UserControl
{
    /// <summary>Creates and initializes the communication log view.</summary>
    public CommunicationLogView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.OldValue is CommunicationManagerViewModel oldViewModel)
        {
            oldViewModel.Messages.CollectionChanged -= OnMessagesCollectionChanged;
        }

        if (eventArgs.NewValue is CommunicationManagerViewModel newViewModel)
        {
            newViewModel.Messages.CollectionChanged += OnMessagesCollectionChanged;
        }
    }

    private void OnMessagesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        if (eventArgs.Action == NotifyCollectionChangedAction.Add && eventArgs.NewItems is { Count: > 0 })
        {
            var newItem = eventArgs.NewItems[^1];
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (MessageListView.Items.Contains(newItem))
                {
                    MessageListView.ScrollIntoView(newItem);
                }
            }), DispatcherPriority.Loaded);
        }
    }
}
