using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

/// <summary>V1 wire DTO; it represents persistent values, never a second live party model.</summary>
public sealed record SavedPokemonV1(uint Personality, ushort Species, byte Level, uint Experience, NatureId Nature,
    byte[] IVs, ushort[] EVs, ushort AbilityId, ushort Hp, SavedMoveV1[] Moves, PrimaryStatusCondition Status,
    byte ToxicCounter, byte SleepTurns, string? Nickname, ushort? HeldItem, byte? Pokerus);
public sealed record SavedMoveV1(int Id, byte Pp, byte MaxPp);
public sealed record SavedItemV1(ushort Id, ushort Count);
public sealed record SavedInventoryV1(int DistinctItemCapacity, string? SourcePocketProfile, SavedItemV1[] Items);
public sealed record SavedRandomV1(uint A, uint B, uint C, uint Counter, uint Stream);
public sealed record GameSaveStateV1(SavedPokemonV1?[] Party, int ActiveSlot, SavedInventoryV1 Inventory, uint Money,
    SavedRandomV1 WorldRandom, WorldPersistentState World, NativeObjectPersistentState Actors);
public sealed record GameSaveV1(string Format, int SchemaVersion, string Compatibility,
    GameSaveStateV1 State, string IntegritySha256);

public sealed record GameSaveResult(bool Success, string Reason, string? PreparedFile = null, string? PreviousFile = null);
public sealed record GameLoadResult(bool Success, string Reason, TraversalSession? Candidate = null);
