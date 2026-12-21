using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveAdditionalContacts()
    {
        const string motherFlag = "FLAG_ENABLE_MOM_MATCH_CALL";
        const string birchFlag = "FLAG_ENABLE_PROF_BIRCH_MATCH_CALL";
        if (_session.WorldSnapshot.Flags.Contains(motherFlag) || _session.WorldSnapshot.Flags.Contains(birchFlag))
            throw new InvalidOperationException("Use an unregistered private Match Call fixture.");
        var menus = _session.Events!.Menus!;
        bool may = _session.PlayerGender == 1;
        string home = may ? "MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F" : "MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F";
        await PreparePokenavPosition(new(home, may ? (ushort)8 : (ushort)2, 5));
        await ForgeCollision(nameof(Facing.Down), "Object");
        await AcknowledgeDewfordInteriorInteraction("register-mom");
        if (!_session.WorldSnapshot.Flags.Contains(motherFlag))
            throw new InvalidOperationException("Mom did not register Match Call.");
        await PreparePokenavPosition(new("MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB", 6, 5));
        await ForgeCollision(nameof(Facing.Up), "Object");
        await AcknowledgeDewfordInteriorInteraction("register-birch");
        if (!_session.WorldSnapshot.Flags.Contains(birchFlag))
            throw new InvalidOperationException("Birch did not register Match Call.");
        TrainerProofKey(Key.Enter);
        await ChoosePokenavEntry(menus, "POKéNAV");
        await ChoosePokenavEntry(menus, "MATCH CALL");
        if (menus.Snapshot.Entries.Count(entry => entry == "MOM") != 1 ||
            menus.Snapshot.Entries.Count(entry => entry == "PROF. BIRCH") != 1)
            throw new InvalidOperationException("Contact list lost or duplicated a registration.");
        await CaptureForgeViewport("registered-contacts");
        await ChoosePokenavEntry(menus, "MOM");
        await ChoosePokenavEntry(menus, "CALL");
        await CaptureForgeViewport("call-mom");
    }
}
