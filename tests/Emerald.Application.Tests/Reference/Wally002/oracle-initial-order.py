"""New immutable oracle: prepare first tie before the first Ralts selection.

Reuses only independent Python generation/PRNG helpers from the earlier oracle.
No C#, C, candidate assembly or runtime result is imported or executed.
"""
from pathlib import Path
import hashlib
import json
from oracle import Random, generate, staged


def simulate(seed):
    random = Random(seed)
    creation = generate(random)
    zig, ralts = creation["zigzagoon"], creation["ralts"]
    hp, pp = [zig["stats"][0], ralts["stats"][0]], [35, 40, 15, 15]
    # Source before-first-turn phase. Trace in this singles context consumes 0.
    before_preparation = random.state()
    next_tie = random.next16("BeforeFirstTurn.InitialTie")*24 >> 16
    preparation = dict(before=before_preparation, after=random.state(), tie=next_tie)
    attack_stage, evasion_stage, turns = 0, 0, []
    for turn in (1, 2):
        before, before_hp, before_pp = random.state(), hp[:], pp[:]
        rejects = []
        while True:
            index = random.next16(f"T{turn}.RaltsMove") & 3
            if index != 3:
                break
            rejects.append(index)
        move, current_tie = (45, 574, 104)[index], next_tie
        quick_rolls = [random.next16(f"T{turn}.QuickDraw.{actor}")*100 >> 16
                       for actor in range(2)]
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
    return dict(seed=seed, creation=creation, initialOrderPreparation=preparation,
                turns=turns, after=after, next=next_value, captureReady=status == "AwaitingAction",
                draws=random.draws[:-1])


if __name__ == "__main__":
    root = Path(__file__).resolve().parent
    output = root/"two-turn-oracles-initial-order.json"
    assert not output.exists(), "Evidence is immutable; use a fresh destination."
    vectors = [simulate(seed) for seed in (0, 1, 67)]
    terminal = next((r for seed in range(10000) if not (r := simulate(seed))["captureReady"]), None)
    data = dict(schema=1, FirstTurnTieBeforeMove=True,
                scope="INDEPENDENT_SOURCE_ORDERED_COMPONENT_CONTRACT_NOT_NATIVE_WHOLE_SCENE_PARITY",
                assumptions=["Only first-tie placement differs from preserved previous oracle",
                             "Source first turn draws initial permutation before move selection",
                             "Singles entry Trace copies Gluttony without RNG, so initial tie commutes with that entry",
                             "No C/C# execution, no frame/intro/entropy RNG claim",
                             "Data, status, item and other scope assumptions of original oracle preserved"],
                vectors=vectors, boundedKoSearch=dict(seedsCheckedUntilFirst=10000 if terminal is None else terminal["seed"]+1,
                                                     counterexample=terminal),
                generatorSha256=hashlib.sha256(Path(__file__).read_bytes()).hexdigest(),
                independentHelpersSha256=hashlib.sha256((root/"oracle.py").read_bytes()).hexdigest(),
                previousOracleSha256=hashlib.sha256((root/"two-turn-oracles.json").read_bytes()).hexdigest())
    output.write_text(json.dumps(data, indent=2)+"\n", encoding="utf-8")
    print(json.dumps(dict(output=str(output), sha256=hashlib.sha256(output.read_bytes()).hexdigest(),
                         vectors=[dict(seed=v["seed"], hp=v["turns"][-1]["afterHp"],
                                       pp=v["turns"][-1]["afterPp"], moves=[t["opponentMove"] for t in v["turns"]],
                                       after=v["after"], next=v["next"], captureReady=v["captureReady"])
                                  for v in vectors],
                         firstTerminalSeed=None if terminal is None else terminal["seed"]), indent=2))
