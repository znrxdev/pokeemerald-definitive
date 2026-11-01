using Emerald.Core;

namespace Emerald.Battle;

/// <summary>Source-backed normal trainer payout formula from
/// GetTrainerMoneyToGive in battle_script_commands.c. Uses the native class
/// symbol imported by Forge; an unimported class is never treated as money=5.</summary>
public static class TrainerRewardCalculator
{
    public static uint ForNormalTrainer(ValidatedTrainerMetadata trainer)
    {
        ArgumentNullException.ThrowIfNull(trainer);
        if (trainer.Party.Count == 0) throw new InvalidOperationException("A trainer payout requires a non-empty source party.");
        var source=SourceTrainerRewards098.GetNormalSingle(trainer.Symbol);
        if(trainer.DoubleBattle||trainer.Party[^1].Level!=source.LastLevel)throw new NotSupportedException("Trainer metadata does not match the normal single-battle payout profile.");
        return source.NormalSinglePayout;
    }
}
