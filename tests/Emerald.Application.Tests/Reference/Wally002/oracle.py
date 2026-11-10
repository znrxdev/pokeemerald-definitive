"""Independent bounded transcript for Wally creation and two shared C# turns.

No C/C# code is executed or imported. Literals are checked against source facts.
This is NOT a native whole-scene/frame RNG oracle: source draws its initial
speed permutation before choosing the wild move; current shared Battle draws
it on its first ResolveTurn, after the caller's explicit move selection.
"""
from pathlib import Path
import hashlib
import json

MASK = (1 << 32) - 1


class Random:
    def __init__(self, seed):
        self.a = self.b = 0
        self.c, self.counter = seed, 1
        self.draws = []
        for _ in range(16):
            self.next32("warmup")
        self.draws = []

    def state(self):
        return [self.a, self.b, self.c, self.counter, 1]

    def next32(self, label):
        before = self.state()
        value = (self.a + self.b + self.counter) & MASK
        self.counter = (self.counter + 1) & MASK
        self.a = self.b ^ (self.b >> 9)
        self.b = (self.c * 9) & MASK
        self.c = (((self.c << 21) | (self.c >> 11)) + value) & MASK
        self.draws.append(dict(label=label, value=value, high16=value >> 16,
                               before=before, after=self.state()))
        return value

    def next16(self, label):
        return self.next32(label) >> 16


def ivs(value):
    return [(value >> shift) & 31 for shift in (0, 5, 10, 16, 21, 26)]


def stats(base, iv, level, personality):
    values = [(2*b+i)*level//100+(level+10 if pos == 0 else 5)
              for pos, (b, i) in enumerate(zip(base, iv))]
    up, down = divmod(personality % 25, 5)
    if up != down:
        values[up+1] = values[up+1]*110//100
        values[down+1] = values[down+1]*90//100
    return values


def generate(random):
    before = random.state()
    zig_pid = random.next32("Zigzagoon.PID")
    zig_iv = random.next32("Zigzagoon.IV")
    zig = dict(species=263, level=7, pid=zig_pid, ivword=zig_iv,
               ivs=ivs(zig_iv), nature=zig_pid % 25, originalAbility=82,
               effectiveAbility=82,
               stats=stats([38, 30, 41, 60, 30, 41], ivs(zig_iv), 7, zig_pid),
               moves=[33], pp=[35])
    rejected = []
    while True:
        ralts_pid = random.next32("Ralts.PID.male")
        if ralts_pid & 255 >= 127:
            break
        rejected.append(ralts_pid)
    ralts_iv = random.next32("Ralts.IV")
    ability = 28 if ralts_pid % 2 == 0 else 36
    ralts = dict(species=280, level=5, pid=ralts_pid, ivword=ralts_iv,
                 rejectedPids=rejected, ivs=ivs(ralts_iv), nature=ralts_pid % 25,
                 originalAbility=ability, effectiveAbility=82 if ability == 36 else ability,
                 stats=stats([28, 25, 25, 40, 45, 35], ivs(ralts_iv), 5, ralts_pid),
                 moves=[45, 574, 104], pp=[40, 15, 15])
    return dict(before=before, after=random.state(), zigzagoon=zig, ralts=ralts,
                trace=dict(activated=ability == 36, copied=82 if ability == 36 else None,
                           draws=0))


def staged(value, stage):
    return value*(10+5*stage)//10 if stage >= 0 else value*10//(10-5*stage)


def simulate(seed):
    random = Random(seed)
    creation = generate(random)
    zig, ralts = creation["zigzagoon"], creation["ralts"]
    hp = [zig["stats"][0], ralts["stats"][0]]
    pp = [35, 40, 15, 15]
    attack_stage, evasion_stage, next_tie = 0, 0, None
    turns = []
    for turn in (1, 2):
        before, before_hp, before_pp = random.state(), hp[:], pp[:]
        rejects = []
        while True:
            index = random.next16(f"T{turn}.RaltsMove") & 3
            if index != 3:
                break
            rejects.append(index)
        move = (45, 574, 104)[index]
        current_tie = (random.next16(f"T{turn}.InitialTie")*24 >> 16
                       if next_tie is None else next_tie)
        # No held item: its chance0 short-circuits. Quick Draw30 draws once
        # per actor even when neither can activate that ability.
        quick_rolls = [random.next16(f"T{turn}.QuickDraw.{actor}")*100 >> 16
                       for actor in range(2)]
        # Every generated level7 Zigzagoon is faster than level5 Ralts.
        assert zig["stats"][3] > ralts["stats"][3]
        actions = []
        pp[0] -= 1
        accuracy = 100*3//(3+evasion_stage)
        accuracy_roll = (None if accuracy == 100 else
                         random.next16(f"T{turn}.TackleAccuracy")*100 >> 16)
        hit = accuracy_roll is None or accuracy_roll >= 100-accuracy
        damage, roll = 0, None
        if hit:
            attack = staged(zig["stats"][1], attack_stage)
            damage = (40*attack*(2*7//5+2)//ralts["stats"][2]//50)+2
            roll = 100-(random.next16(f"T{turn}.TackleDamage")*16 >> 16)
            damage = max(1, damage*roll//100*3//2)
            if damage >= hp[1]:
                random.next16(f"T{turn}.TackleLethalAdjustment")
            hp[1] = max(0, hp[1]-damage)
        actions.append(dict(actor=0, move=33, executed=True, hit=hit,
                            accuracy=accuracy, accuracyRoll=accuracy_roll,
                            critical=False, criticalDraws=0, damage=damage, rollPercent=roll))
        if hp[1] == 0:
            actions.append(dict(actor=1, move=None, executed=False, hit=False, damage=0))
            status = "Won"
        else:
            pp[index+1] -= 1
            r_damage, r_roll = 0, None
            if move == 45:
                attack_stage -= 1
            elif move == 104:
                evasion_stage += 1
            else:
                r_damage = (40*ralts["stats"][4]*(2*5//5+2)//zig["stats"][5]//50)+2
                r_roll = 100-(random.next16(f"T{turn}.DisarmingVoiceDamage")*16 >> 16)
                r_damage = max(1, r_damage*r_roll//100*3//2)
                if r_damage >= hp[0]:
                    random.next16(f"T{turn}.VoiceLethalAdjustment")
                hp[0] = max(0, hp[0]-r_damage)
            actions.append(dict(actor=1, move=move, executed=True, hit=True,
                                critical=False, criticalDraws=0,
                                damage=r_damage, rollPercent=r_roll))
            status = "Lost" if hp[0] == 0 else "AwaitingAction"
            if status == "AwaitingAction":
                next_tie = random.next16(f"T{turn}.EndTurnTie")*24 >> 16
        turns.append(dict(number=turn, before=before, after=random.state(),
                          opponentSlot=index, rejectedSlots=rejects, opponentMove=move,
                          initialTie=current_tie, quickDrawPercentRolls=quick_rolls,
                          nextTie=next_tie if status == "AwaitingAction" else None,
                          beforeHp=before_hp, afterHp=hp[:], beforePp=before_pp, afterPp=pp[:],
                          playerAttackStage=6+attack_stage, opponentEvasionStage=6+evasion_stage,
                          actions=actions, status=status))
        if status != "AwaitingAction":
            break
    after = random.state()
    next_value = random.next32("NextValueProbeNotConsumedByScenario")
    return dict(seed=seed, creation=creation, turns=turns, after=after, next=next_value,
                capturedByTwoTurnScenario=False, captureReady=turns[-1]["status"] == "AwaitingAction",
                draws=random.draws[:-1])


if __name__ == "__main__":
    root = Path(__file__).resolve().parent
    output = root/"two-turn-oracles.json"
    assert not output.exists(), "Outputs are immutable; use a fresh oracle directory."
    vectors = [simulate(seed) for seed in (0, 1, 67)]
    counterexample = next((result for seed in range(10000)
                           if not (result := simulate(seed))["captureReady"]), None)
    data = dict(schema=1, scope="INDEPENDENT_SHARED_CSHARP_TWO_TURN_CONTRACT_NOT_NATIVE_SCENE_PARITY",
                convention=dict(state="A,B,C,Counter,Stream", stats="HP,Atk,Def,Speed,SpA,SpD",
                                pp="Zigzagoon Tackle,Ralts Growl,DisarmingVoice,DoubleTeam"),
                assumptions=["No held items, no status, EV0", "No shiny rerolls/charms/lure",
                             "Application selects Ralts move with Random16&3 before ResolveTurn",
                             "CatchTutorial critical suppression; no critical RNG",
                             "Existing shared damage/accuracy/stage/order semantics, literal independent Python",
                             "Entry Trace copies Gluttony without RNG",
                             "No native whole-scene entropy, battle intro or animation RNG included"],
                vectors=vectors, boundedKoSearch=dict(seedsCheckedUntilFirst=10000 if counterexample is None else counterexample["seed"]+1,
                                                     counterexample=counterexample),
                generatorSha256=hashlib.sha256(Path(__file__).read_bytes()).hexdigest())
    output.write_text(json.dumps(data, indent=2)+"\n", encoding="utf-8")
    print(json.dumps(dict(output=str(output), sha256=hashlib.sha256(output.read_bytes()).hexdigest(),
                          vectors=[dict(seed=v["seed"], turns=v["turns"], after=v["after"], next=v["next"])
                                   for v in vectors],
                          firstTerminalSeed=None if counterexample is None else counterexample["seed"]), indent=2))
