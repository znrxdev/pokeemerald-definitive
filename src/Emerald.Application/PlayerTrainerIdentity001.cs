namespace Emerald.Application;

/// <summary>Session identity owned by Application. A valid OTID can be zero; absence is null.</summary>
public sealed record PlayerTrainerIdentity001(uint OriginalTrainerId);

public enum PlayerIdentityOrigin001
{
    Absent, PendingNewGameBoundary, NewGameBoundary, ExplicitDiagnostic, RestoredV2, MissingInLegacyV1
}

public sealed partial class ApplicationGameState
{
    private ushort? _generatedTrainerIdLower;
    private bool _identityInitializationAllowed = true;
    public PlayerTrainerIdentity001? PlayerIdentity { get; private set; }
    public PlayerIdentityOrigin001 IdentityOrigin { get; private set; }
    public bool IsPlayerIdentityInitializationPending => _generatedTrainerIdLower.HasValue;

    /// <summary>4730 main.c:SeedRngAndSetTrainerId. The caller must supply the captured timer seed.
    /// This is only the identity boundary, not an implementation of the entire intro/new game.</summary>
    public void BeginNewGamePlayerIdentity(uint timerSeed)
    {
        RequireIdentityInitialization();
        _random = new(timerSeed);
        _generatedTrainerIdLower = _random.Next16();
        IdentityOrigin = PlayerIdentityOrigin001.PendingNewGameBoundary;
    }

    /// <summary>4730 new_game.c:InitPlayerTrainerId. Consumes the current stream without reseeding;
    /// any intervening source operations belong between Begin and this call.</summary>
    public PlayerTrainerIdentity001 CompleteNewGamePlayerIdentity()
    {
        if (PlayerIdentity is not null || _generatedTrainerIdLower is not { } lower)
            throw new InvalidOperationException("Player identity must be prepared once before completion.");
        uint value = ((uint)_random.Next16() << 16) | lower;
        PlayerIdentity = new(value); _generatedTrainerIdLower = null;
        IdentityOrigin = PlayerIdentityOrigin001.NewGameBoundary;
        return PlayerIdentity;
    }

    public void InitializeExplicitDiagnosticIdentity(uint originalTrainerId)
    {
        RequireIdentityInitialization();
        PlayerIdentity = new(originalTrainerId); IdentityOrigin = PlayerIdentityOrigin001.ExplicitDiagnostic;
    }

    private void RequireIdentityInitialization()
    {
        if (!_identityInitializationAllowed || PlayerIdentity is not null || IsPlayerIdentityInitializationPending)
            throw new InvalidOperationException("Identity cannot be initialized twice or invented for a loaded legacy V1 session.");
    }

    internal void RestorePlayerIdentity(PlayerTrainerIdentity001? identity)
    {
        if (!_identityInitializationAllowed || PlayerIdentity is not null || IsPlayerIdentityInitializationPending)
            throw new InvalidOperationException("Only a newly prepared load candidate can restore identity.");
        PlayerIdentity = identity; _identityInitializationAllowed = false;
        IdentityOrigin = identity is null ? PlayerIdentityOrigin001.MissingInLegacyV1 : PlayerIdentityOrigin001.RestoredV2;
    }
}
