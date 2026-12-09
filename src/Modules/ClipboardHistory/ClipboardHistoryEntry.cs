namespace Trayforge.Modules.ClipboardHistory;

/// <summary>
/// One plain-text clipboard capture. <see cref="CapturedAt"/> is the UTC time it was recorded.
/// </summary>
public sealed record ClipboardHistoryEntry(Guid Id, string Text, DateTimeOffset CapturedAt);
