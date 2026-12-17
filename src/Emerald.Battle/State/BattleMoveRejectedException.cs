namespace Emerald.Battle;

/// <summary>The selected move could not pass preflight. The turn has not begun.</summary>
public sealed class BattleMoveRejectedException(NotSupportedException cause) : InvalidOperationException(cause.Message, cause);
