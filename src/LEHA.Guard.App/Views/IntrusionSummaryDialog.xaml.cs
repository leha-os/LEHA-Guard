using System.Windows;
using System.Windows.Input;
using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Views;

public partial class IntrusionSummaryDialog : Window
{
    public IntrusionSummaryDialog(ProtectionSession session, List<IntrusionEvent> events)
    {
        InitializeComponent();
        SummaryHeadline.Text = $"{events.Count} intrusion event(s) captured during protected session";
        TimeSpan dur = (session.EndedUtc ?? DateTimeOffset.UtcNow) - session.StartedUtc;
        SummaryMeta.Text = $"Duration: {dur:hh\\:mm\\:ss} â€¢ Unlock: {session.UnlockMethod} â€¢ Wrong PIN Attempts: {session.WrongPinAttempts}";
        EventsList.ItemsSource = events;
    }

    private void OnInspectClick(object sender, RoutedEventArgs e)
    {
        if (EventsList.SelectedItem is IntrusionEvent ev)
        {
            var viewer = new EvidenceViewerDialog(ev) { Owner = this };
            viewer.ShowDialog();
        }
    }

    private void OnEventDoubleClick(object sender, MouseButtonEventArgs e) => OnInspectClick(sender, e);
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}

