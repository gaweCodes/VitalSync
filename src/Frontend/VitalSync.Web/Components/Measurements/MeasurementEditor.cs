using System.Globalization;
using Microsoft.AspNetCore.Components.Forms;
using VitalSync.DesignSystem.Patterns.Feedback;
using VitalSync.Web.Measurements;

namespace VitalSync.Web.Components.Measurements;

internal sealed class MeasurementEditor<TEntry> : IDisposable
{
    private const string RejectedInput = "Bitte Eingabe prüfen";

    private readonly CancellationTokenSource _lifetime = new();
    private readonly EditContext _editContext;
    private readonly ValidationMessageStore _serverErrors;
    private readonly Func<TEntry, DateOnly> _dayOf;
    private readonly ToastService _toasts;
    private readonly IReadOnlyList<MeasurementField> _fields;
    private Func<ValueTask>? _pendingFocus;

    public MeasurementEditor(
        EditContext editContext,
        IReadOnlyList<TEntry> history,
        Func<TEntry, DateOnly> dayOf,
        ToastService toasts,
        IReadOnlyList<MeasurementField> fields)
    {
        _editContext = editContext;
        _dayOf = dayOf;
        _toasts = toasts;
        _fields = fields;
        Entries = [.. history.OrderByDescending(dayOf)];

        _serverErrors = new ValidationMessageStore(editContext);
        editContext.OnFieldChanged += ForgetServerError;
        editContext.OnValidationRequested += ForgetServerErrors;
    }

    public IReadOnlyList<TEntry> Entries { get; private set; }

    public async Task SaveAsync(Func<CancellationToken, MeasurementRequest<TEntry>> record)
    {
        var request = record(_lifetime.Token);

        MeasurementRecording recording;
        try
        {
            recording = await request.Recording.ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }

        switch (recording)
        {
            case MeasurementRecording.Recorded recorded:
                var entry = request.Entry(recorded.Measurement);
                var day = _dayOf(entry);
                Entries = [.. Entries.Where(kept => _dayOf(kept) != day).Append(entry).OrderByDescending(_dayOf)];
                _toasts.ShowSuccess("Messwert gespeichert", $"Der Wert vom {Displayed(day)} ist gespeichert.");
                break;
            case MeasurementRecording.Rejected rejected when MarkRejected(rejected.Fields) is { } firstRejected:
                _pendingFocus = firstRejected;
                break;
            default:
                _toasts.ShowCritical("Speichern fehlgeschlagen", "Deine Angaben sind nicht gespeichert. Versuche es noch einmal.");
                break;
        }
    }

    public async Task<bool> RemoveAsync(DateOnly day, Func<DateOnly, CancellationToken, Task<MeasurementRemoval>> remove)
    {
        MeasurementRemoval removal;
        try
        {
            removal = await remove(day, _lifetime.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return false;
        }

        if (removal is not MeasurementRemoval.Removed)
        {
            _toasts.ShowCritical("Entfernen fehlgeschlagen", "Der Eintrag ist nicht entfernt. Versuche es noch einmal.");
            return false;
        }

        Entries = [.. Entries.Where(entry => _dayOf(entry) != day)];
        _toasts.ShowSuccess("Eintrag entfernt", $"Der Eintrag vom {Displayed(day)} ist entfernt.");
        return true;
    }

    public async ValueTask FocusPendingAsync()
    {
        if (_pendingFocus is { } focus)
        {
            _pendingFocus = null;
            await focus().ConfigureAwait(true);
        }
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
        _editContext.OnFieldChanged -= ForgetServerError;
        _editContext.OnValidationRequested -= ForgetServerErrors;
    }

    private static string Displayed(DateOnly day) => day.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture);

    private Func<ValueTask>? MarkRejected(IReadOnlyList<string> rejected)
    {
        Func<ValueTask>? first = null;
        foreach (var field in _fields)
        {
            if (rejected.Contains(field.Name, StringComparer.OrdinalIgnoreCase))
            {
                _serverErrors.Add(new FieldIdentifier(_editContext.Model, field.Name), RejectedInput);
                first ??= field.Focus;
            }
        }

        if (first is not null)
        {
            _editContext.NotifyValidationStateChanged();
        }

        return first;
    }

    private void ForgetServerError(object? sender, FieldChangedEventArgs e) => _serverErrors.Clear(e.FieldIdentifier);

    private void ForgetServerErrors(object? sender, ValidationRequestedEventArgs e) => _serverErrors.Clear();
}
