using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private Button _editTrainers = null!, _editEncounters = null!;
    private ConfirmationDialog _trainerDialog = null!, _encounterDialog = null!;
    private ItemList _trainerList = null!, _trainerPartyList = null!, _encounterSlotList = null!;
    private LineEdit _trainerId = null!, _trainerName = null!, _trainerClass = null!;
    private CheckBox _matchCall = null!;
    private LineEdit _contactLocation = null!, _contactFlag = null!;
    private TextEdit _contactPages = null!;
    private LineEdit _partyMoves = null!;
    private SpinBox _trainerReward = null!, _partyLevel = null!, _encounterRate = null!,
        _partyHeldItem = null!, _partyAbility = null!, _encounterMinLevel = null!, _encounterMaxLevel = null!, _encounterWeight = null!;
    private OptionButton _partySpecies = null!, _encounterSpecies = null!, _encounterMethod = null!;
    private Label _trainerNotice = null!, _encounterNotice = null!;
    private List<NativeTrainerDefinition> _trainerDraft = [];
    private List<NativeTrainerMember> _trainerPartyDraft = [];
    private List<NativeWildEncounterSlot> _encounterSlotDraft = [];
    private string? _trainerOriginalId;
    private string? _encounterMapId;
    private bool _trainerHasDraft, _refreshingTrainerList, _refreshingPartyList, _refreshingEncounterSlots;

    private bool CombatContentDialogOpen => _trainerDialog?.Visible == true || _encounterDialog?.Visible == true;

    private void BuildCombatContentCommands(Container? toolbar, Container? mapCommands)
    {
        if (toolbar is not null)
            _editTrainers = Command(toolbar, "Trainers…", ShowTrainerDefinitions, "Edit project-level trainer definitions and ordered parties.");
        if (mapCommands is not null)
            _editEncounters = Command(mapCommands, "Encounters…", ShowMapEncounters, "Edit this map's ordered land, water or Old Rod encounter slots and weights.");
    }

    private void BuildCombatContentDialogs()
    {
        BuildTrainerDialog();
        BuildEncounterDialog();
    }

    private void BuildTrainerDialog()
    {
        _trainerDialog = new ConfirmationDialog
        {
            Title = Tr("Project trainer definitions"), OkButtonText = Tr("Apply trainers"), DialogHideOnOk = false
        };
        _trainerDialog.Confirmed += ApplyTrainerDraft;
        var columns = Row(12);
        var navigation = Column(6);
        navigation.CustomMinimumSize = new Vector2(330, 0);
        _trainerList = new ItemList { CustomMinimumSize = new Vector2(205, 200), SizeFlagsVertical = SizeFlags.ExpandFill };
        _trainerList.ItemSelected += SelectTrainer;
        navigation.AddChild(_trainerList);
        var trainerCommands = Row(5);
        Command(trainerCommands, "New", BeginTrainer, "Create a trainer with a new stable ID.");
        Command(trainerCommands, "Remove", RemoveTrainer, "Remove the selected definition; references are checked on apply.");
        navigation.AddChild(trainerCommands);
        _matchCall = new CheckBox { Text = Tr("Match Call after victory") };
        navigation.AddChild(_matchCall);
        var contact = Column(4);
        contact.Visible = false;
        _matchCall.Toggled += enabled => contact.Visible = enabled;
        _contactLocation = new LineEdit { MaxLength = 48, PlaceholderText = Tr("Location") };
        _contactFlag = new LineEdit { PlaceholderText = Tr("Optional FLAG_…"),
            TooltipText = Tr("Require this extra story flag to register the trainer.") };
        _contactPages = new TextEdit { CustomMinimumSize = new Vector2(0, 124),
            WrapMode = TextEdit.LineWrappingMode.Boundary };
        contact.AddChild(_contactLocation);
        contact.AddChild(_contactFlag);
        contact.AddChild(TextLabel("One page per line · max 84", 12, StudioTheme.Muted));
        contact.AddChild(_contactPages);
        navigation.AddChild(contact);
        columns.AddChild(Panel(navigation, StudioTheme.Panel));

        var form = Column(6);
        _trainerId = new LineEdit { MaxLength = 64 };
        AddField(form, "Trainer ID", _trainerId);
        _trainerName = new LineEdit { MaxLength = 24 };
        AddField(form, "Name", _trainerName);
        _trainerClass = new LineEdit { MaxLength = 24 };
        AddField(form, "Class", _trainerClass);
        _trainerReward = new SpinBox { MinValue = 0, MaxValue = 999_999, Step = 1 };
        AddField(form, "Reward money", _trainerReward);
        form.AddChild(TextLabel("Party order", 14, StudioTheme.Muted));
        _trainerPartyList = new ItemList { CustomMinimumSize = new Vector2(0, 130), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _trainerPartyList.ItemSelected += SelectPartyMember;
        form.AddChild(_trainerPartyList);
        var memberForm = Row(5);
        _partySpecies = BuildSpeciesPicker();
        _partySpecies.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        memberForm.AddChild(_partySpecies);
        _partyLevel = new SpinBox { MinValue = 1, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(84, 0) };
        memberForm.AddChild(_partyLevel);
        form.AddChild(memberForm);
        _partyMoves = new LineEdit { PlaceholderText = Tr("e.g. 33, 45") };
        AddField(form, "Move IDs (blank uses level-up moves)", _partyMoves);
        _partyHeldItem = new SpinBox { MinValue = 0, MaxValue = ushort.MaxValue, Step = 1 };
        _partyAbility = new SpinBox { MinValue = 0, MaxValue = ushort.MaxValue, Step = 1 };
        AddField(form, "Held item ID (0 = none)", _partyHeldItem);
        AddField(form, "Ability ID (0 = default)", _partyAbility);
        var memberCommands = Row(5);
        Command(memberCommands, "Add member", AddPartyMember, "Append a new party member.");
        Command(memberCommands, "Update", SavePartyMember, "Update the selected member while retaining its optional battle data.");
        Command(memberCommands, "↑", () => MovePartyMember(-1), "Move the selected member earlier in the battle party.");
        Command(memberCommands, "↓", () => MovePartyMember(1), "Move the selected member later in the battle party.");
        Command(memberCommands, "Remove", RemovePartyMember, "Remove the selected party member.");
        form.AddChild(memberCommands);
        form.AddChild(TextLabel("Move IDs are optional; leave blank to use the species' level-up set.", 11, StudioTheme.Muted));
        _trainerNotice = FormError(form);
        _trainerNotice.CustomMinimumSize = new Vector2(0, 42);
        var trainerPanel = Panel(form, StudioTheme.Page);
        trainerPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.AddChild(trainerPanel);
        _trainerDialog.AddChild(columns);
        _trainerDialog.AddButton(Tr("Remove trainer"), true, "remove");
        _trainerDialog.CustomAction += action => { if (action == "remove") RemoveTrainer(); };
        AddChild(_trainerDialog);
    }

    private void BuildEncounterDialog()
    {
        _encounterDialog = new ConfirmationDialog
        {
            Title = Tr("Land encounters"), OkButtonText = Tr("Apply encounters"), DialogHideOnOk = false
        };
        _encounterDialog.Confirmed += ApplyEncounterDraft;
        var form = Column(7);
        _encounterMethod = new OptionButton();
        _encounterMethod.AddItem("Land", (int)NativeEncounterMethod.Land);
        _encounterMethod.AddItem("Water", (int)NativeEncounterMethod.Water);
        _encounterMethod.AddItem("Old Rod", (int)NativeEncounterMethod.OldRod);
        _encounterMethod.ItemSelected += _ => LoadEncounterMethodDraft();
        AddField(form, "Method", _encounterMethod);
        _encounterRate = new SpinBox { MinValue = 1, MaxValue = 180, Step = 1 };
        AddField(form, "Encounter rate", _encounterRate);
        form.AddChild(TextLabel("Ordered slots · weights must total 100", 13, StudioTheme.Muted));
        _encounterSlotList = new ItemList { CustomMinimumSize = new Vector2(520, 190), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _encounterSlotList.ItemSelected += SelectEncounterSlot;
        form.AddChild(_encounterSlotList);
        var slotForm = Row(5);
        _encounterSpecies = BuildSpeciesPicker();
        _encounterSpecies.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddField(form, "Species", _encounterSpecies);
        _encounterMinLevel = new SpinBox { MinValue = 1, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(82, 0) };
        _encounterMaxLevel = new SpinBox { MinValue = 1, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(82, 0) };
        _encounterWeight = new SpinBox { MinValue = 1, MaxValue = 100, Step = 1, CustomMinimumSize = new Vector2(82, 0) };
        AddField(form, "Min · max · weight", slotForm);
        slotForm.AddChild(_encounterMinLevel);
        slotForm.AddChild(_encounterMaxLevel);
        slotForm.AddChild(_encounterWeight);
        var slotCommands = Row(5);
        Command(slotCommands, "Add slot", AddEncounterSlot, "Append another ordered encounter slot.");
        Command(slotCommands, "Update", SaveEncounterSlot, "Update the selected slot.");
        Command(slotCommands, "↑", () => MoveEncounterSlot(-1), "Move this encounter slot earlier in the weighted table.");
        Command(slotCommands, "↓", () => MoveEncounterSlot(1), "Move this encounter slot later in the weighted table.");
        Command(slotCommands, "Remove", RemoveEncounterSlot, "Remove the selected encounter slot.");
        form.AddChild(slotCommands);
        form.AddChild(TextLabel("Level bounds are inclusive. Remove all slots and apply to clear this map's table.", 11, StudioTheme.Muted));
        _encounterNotice = FormError(form);
        _encounterNotice.CustomMinimumSize = new Vector2(0, 42);
        _encounterDialog.AddChild(form);
        AddChild(_encounterDialog);
    }

    private static OptionButton BuildSpeciesPicker()
    {
        var picker = new OptionButton { FitToLongestItem = false, CustomMinimumSize = new Vector2(245, 0) };
        foreach (ValidatedSpeciesMetadata species in SpeciesCatalog.ValidatedMetadata.Values.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
            picker.AddItem($"{species.Name} · {species.Id}", species.Id);
        return picker;
    }

    private void UpdateCombatContentCommands()
    {
        if (_editTrainers is not null) _editTrainers.Disabled = _source is null;
        if (_editEncounters is not null) _editEncounters.Disabled = ActiveMap is null;
    }

    private void ShowTrainerDefinitions()
    {
        if (_source is not { } source) return;
        _trainerDraft = source.Project.Trainers?.ToList() ?? [];
        _trainerHasDraft = false;
        _trainerOriginalId = null;
        RefreshTrainerList();
        if (_trainerDraft.Count > 0) SelectTrainerById(_trainerDraft[0].Id);
        else BeginTrainer();
        _trainerDialog.PopupCentered(new Vector2I(940, 720));
    }

    private void RefreshTrainerList()
    {
        _refreshingTrainerList = true;
        _trainerList.Clear();
        foreach (NativeTrainerDefinition trainer in _trainerDraft)
        {
            int item = _trainerList.AddItem($"{trainer.ClassName} {trainer.Name} · {trainer.Id}");
            _trainerList.SetItemMetadata(item, trainer.Id);
            if (trainer.Id == _trainerOriginalId)
                _trainerList.Select(item);
        }
        if (_trainerList.IsAnythingSelected())
            _trainerList.EnsureCurrentIsVisible();
        _refreshingTrainerList = false;
    }

    private void SelectTrainer(long selected)
    {
        if (_refreshingTrainerList) return;
        string nextId = _trainerList.GetItemMetadata((int)selected).AsString();
        if (_trainerHasDraft && !SaveTrainerToDraft(showNotice: false))
        {
            if (_trainerOriginalId is not null) SelectTrainerById(_trainerOriginalId);
            return;
        }
        if (_trainerDraft.FirstOrDefault(trainer => trainer.Id == nextId) is { } trainer) LoadTrainerForm(trainer);
    }

    private void SelectTrainerById(string id)
    {
        int index = _trainerDraft.FindIndex(trainer => trainer.Id == id);
        if (index >= 0)
        {
            _trainerList.Select(index);
            LoadTrainerForm(_trainerDraft[index]);
        }
    }

    private void LoadTrainerForm(NativeTrainerDefinition trainer)
    {
        _trainerOriginalId = trainer.Id;
        _trainerHasDraft = true;
        _trainerId.Text = trainer.Id;
        _trainerId.Editable = false;
        _trainerName.Text = trainer.Name;
        _trainerClass.Text = trainer.ClassName;
        _trainerReward.Value = trainer.RewardMoney;
        LoadMatchCall(trainer.MatchCall);
        _trainerPartyDraft = trainer.Party.ToList();
        _trainerNotice.Text = "";
        RefreshTrainerPartyList();
        if (_trainerPartyDraft.Count > 0) SelectPartyMember(0);
        else _partyLevel.Value = 5;
        RefreshTrainerList();
    }

    private void LoadMatchCall(NativeTrainerContact? contact)
    {
        _matchCall.ButtonPressed = contact is not null;
        _contactLocation.Text = contact?.Location ?? "";
        _contactFlag.Text = contact?.RegistrationFlag ?? "";
        _contactPages.Text = contact is null ? "" : string.Join('\n', contact.Pages);
    }

    private void BeginTrainer()
    {
        if (_trainerHasDraft && !SaveTrainerToDraft(showNotice: false)) return;
        string id = NextTrainerId();
        _trainerOriginalId = null;
        _trainerHasDraft = true;
        _trainerId.Text = id;
        _trainerId.Editable = true;
        _trainerName.Text = "";
        _trainerClass.Text = "";
        _trainerReward.Value = 0;
        LoadMatchCall(null);
        _trainerPartyDraft = [new NativeTrainerMember((ushort)SpeciesId.Treecko, 5)];
        _trainerNotice.Text = "";
        SelectSpecies(_partySpecies, (ushort)SpeciesId.Treecko);
        _partyLevel.Value = 5;
        RefreshTrainerPartyList();
        _trainerPartyList.Select(0);
    }

    private string NextTrainerId()
    {
        for (int number = 1; ; number++)
        {
            string id = $"trainer-{number}";
            if (_trainerDraft.All(trainer => trainer.Id != id)) return id;
        }
    }

    private bool SaveTrainerToDraft(bool showNotice = true)
    {
        string id = _trainerOriginalId ?? _trainerId.Text.Trim();
        string name = _trainerName.Text.Trim();
        string trainerClass = _trainerClass.Text.Trim();
        if (id.Length == 0 || name.Length == 0 || trainerClass.Length == 0)
            return TrainerInputError("Enter a stable trainer ID, name and class.", showNotice);
        if (_trainerPartyDraft.Count is < 1 or > 6)
            return TrainerInputError("A trainer party must contain between 1 and 6 members.", showNotice);
        int existing = _trainerDraft.FindIndex(trainer => trainer.Id == id);
        if (_trainerOriginalId is null && existing >= 0)
            return TrainerInputError("That trainer ID is already in use.", showNotice);
        var trainer = existing >= 0
            ? _trainerDraft[existing] with { Name = name, ClassName = trainerClass, RewardMoney = (uint)_trainerReward.Value, Party = _trainerPartyDraft.ToArray() }
            : new NativeTrainerDefinition(id, name, trainerClass, _trainerPartyDraft.ToArray(), (uint)_trainerReward.Value);
        string flag = _contactFlag.Text.Trim();
        trainer = trainer with
        {
            MatchCall = _matchCall.ButtonPressed ? new NativeTrainerContact(_contactLocation.Text.Trim(),
                _contactPages.Text.Split('\n'), flag.Length == 0 ? null : flag) : null
        };
        if (existing >= 0) _trainerDraft[existing] = trainer;
        else _trainerDraft.Add(trainer);
        _trainerOriginalId = id;
        _trainerId.Editable = false;
        _trainerHasDraft = true;
        _trainerNotice.Text = "";
        RefreshTrainerList();
        return true;
    }

    private bool TrainerInputError(string message, bool showNotice)
    {
        if (showNotice) _trainerNotice.Text = Tr(message);
        return false;
    }

    private void ApplyTrainerDraft()
    {
        if (_source is not { } source || _trainerHasDraft && !SaveTrainerToDraft()) return;
        NativeProject draft = source.Project with { Trainers = _trainerDraft.ToArray() };
        var validation = ForgeWorkspace.Validate(source with { Project = draft });
        var existing = ForgeWorkspace.Validate(source);
        var introduced = validation.Where(issue => !existing.Contains(issue)).ToArray();
        if (introduced.Length > 0)
        {
            ShowDiagnostics(introduced);
            _trainerNotice.Text = Tr("The shared validator found issues; keep editing the trainer definitions.");
            return;
        }
        Commit(draft);
        _trainerDialog.Hide();
    }

    private void RemoveTrainer()
    {
        if (_trainerOriginalId is not { } id) return;
        _trainerDraft.RemoveAll(trainer => trainer.Id == id);
        _trainerHasDraft = false;
        _trainerOriginalId = null;
        RefreshTrainerList();
        if (_trainerDraft.Count > 0) SelectTrainerById(_trainerDraft[0].Id);
        else ClearTrainerForm();
    }

    private void ClearTrainerForm()
    {
        _trainerOriginalId = null;
        _trainerHasDraft = false;
        _trainerId.Text = _trainerName.Text = _trainerClass.Text = "";
        LoadMatchCall(null);
        _trainerId.Editable = true;
        _trainerReward.Value = 0;
        _trainerPartyDraft = [];
        _trainerNotice.Text = "";
        RefreshTrainerPartyList();
    }

    private void RefreshTrainerPartyList()
    {
        _refreshingPartyList = true;
        _trainerPartyList.Clear();
        for (int index = 0; index < _trainerPartyDraft.Count; index++)
        {
            NativeTrainerMember member = _trainerPartyDraft[index];
            string name = SpeciesCatalog.TryGetMetadata(member.Species, out ValidatedSpeciesMetadata metadata) ? metadata.Name : member.Species.ToString();
            int item = _trainerPartyList.AddItem($"{index + 1}. {name} · Lv. {member.Level}");
            _trainerPartyList.SetItemMetadata(item, index);
        }
        _refreshingPartyList = false;
    }

    private void SelectPartyMember(long selected)
    {
        if (_refreshingPartyList || selected < 0 || selected >= _trainerPartyDraft.Count) return;
        NativeTrainerMember member = _trainerPartyDraft[(int)selected];
        SelectSpecies(_partySpecies, member.Species);
        if (_partySpecies.GetSelectedId() != member.Species) _partySpecies.Select(-1);
        _partyLevel.Value = member.Level;
        _partyMoves.Text = member.Moves is { } moves ? string.Join(", ", moves) : "";
        _partyHeldItem.Value = member.HeldItem ?? 0;
        _partyAbility.Value = member.Ability ?? 0;
    }

    private bool TryReadCurrentPartyMember(out NativeTrainerMember member)
    {
        member = null!;
        int species = _partySpecies.GetSelectedId();
        if (species <= 0)
        {
            _trainerNotice.Text = Tr("Choose a supported species before updating this party member.");
            return false;
        }

        ushort[]? moves = null;
        string moveText = _partyMoves.Text.Trim();
        if (moveText.Length > 0)
        {
            string[] parts = moveText.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length is < 1 or > 4)
            {
                _trainerNotice.Text = Tr("Enter one to four comma-separated move IDs, or leave the field blank.");
                return false;
            }

            var parsedMoves = new ushort[parts.Length];
            for (int index = 0; index < parts.Length; index++)
            {
                if (!ushort.TryParse(parts[index], out parsedMoves[index]) || parsedMoves[index] == 0)
                {
                    _trainerNotice.Text = Tr("Move IDs must be positive integers.");
                    return false;
                }
            }
            if (parsedMoves.Distinct().Count() != parsedMoves.Length)
            {
                _trainerNotice.Text = Tr("Move IDs must be distinct.");
                return false;
            }
            moves = parsedMoves;
        }

        member = new NativeTrainerMember((ushort)species, (byte)_partyLevel.Value, moves,
            _partyHeldItem.Value > 0 ? (ushort)_partyHeldItem.Value : null,
            _partyAbility.Value > 0 ? (ushort)_partyAbility.Value : null);
        _trainerNotice.Text = "";
        return true;
    }

    private void AddPartyMember()
    {
        if (!TryReadCurrentPartyMember(out NativeTrainerMember member)) return;
        _trainerPartyDraft.Add(member);
        RefreshTrainerPartyList();
        _trainerPartyList.Select(_trainerPartyDraft.Count - 1);
    }

    private void SavePartyMember()
    {
        int selected = _trainerPartyList.GetSelectedItems().FirstOrDefault(-1);
        if (selected < 0 || selected >= _trainerPartyDraft.Count ||
            !TryReadCurrentPartyMember(out NativeTrainerMember edited)) return;
        _trainerPartyDraft[selected] = edited;
        RefreshTrainerPartyList();
        _trainerPartyList.Select(selected);
    }

    private void MovePartyMember(int direction)
    {
        int selected = _trainerPartyList.GetSelectedItems().FirstOrDefault(-1);
        int next = selected + direction;
        if (selected < 0 || next < 0 || next >= _trainerPartyDraft.Count) return;
        (_trainerPartyDraft[selected], _trainerPartyDraft[next]) = (_trainerPartyDraft[next], _trainerPartyDraft[selected]);
        RefreshTrainerPartyList();
        _trainerPartyList.Select(next);
    }

    private void RemovePartyMember()
    {
        int selected = _trainerPartyList.GetSelectedItems().FirstOrDefault(-1);
        if (selected < 0 || selected >= _trainerPartyDraft.Count) return;
        _trainerPartyDraft.RemoveAt(selected);
        RefreshTrainerPartyList();
        if (_trainerPartyDraft.Count > 0) _trainerPartyList.Select(Math.Min(selected, _trainerPartyDraft.Count - 1));
    }

    private void ShowMapEncounters()
    {
        if (ActiveMap is not { } map) return;
        _encounterMapId = map.Id;
        _encounterMethod.Select(_encounterMethod.GetItemIndex((int)NativeEncounterMethod.Land));
        LoadEncounterMethodDraft();
        _encounterNotice.Text = "";
        _encounterDialog.Title = Tr("Encounters · {0}").FormatWith(map.Name);
        _encounterDialog.PopupCentered(new Vector2I(700, 500));
    }

    private void LoadEncounterMethodDraft()
    {
        if (_encounterMapId is not { } mapId || _source is not { } source) return;
        NativeMap? map = source.Project.Maps.FirstOrDefault(item => item.Id == mapId);
        if (map is null) return;
        var method = (NativeEncounterMethod)_encounterMethod.GetSelectedId();
        NativeWildEncounterTable? table = map.Encounters?.FirstOrDefault(item => item.Method == method);
        _encounterRate.Value = table?.Rate ?? 180;
        _encounterSlotDraft = table?.Slots.ToList() ?? [];
        _encounterNotice.Text = "";
        RefreshEncounterSlots();
        if (_encounterSlotDraft.Count > 0) SelectEncounterSlot(0);
        else
        {
            SelectSpecies(_encounterSpecies, (ushort)SpeciesId.Treecko);
            _encounterMinLevel.Value = _encounterMaxLevel.Value = 5;
            _encounterWeight.Value = 100;
        }
    }

    private void RefreshEncounterSlots()
    {
        _refreshingEncounterSlots = true;
        _encounterSlotList.Clear();
        for (int index = 0; index < _encounterSlotDraft.Count; index++)
        {
            NativeWildEncounterSlot slot = _encounterSlotDraft[index];
            string name = SpeciesCatalog.TryGetMetadata(slot.Species, out ValidatedSpeciesMetadata metadata) ? metadata.Name : slot.Species.ToString();
            int item = _encounterSlotList.AddItem($"{index + 1}. {name} · Lv. {slot.MinLevel}–{slot.MaxLevel} · {slot.Weight}%");
            _encounterSlotList.SetItemMetadata(item, index);
        }
        _refreshingEncounterSlots = false;
    }

    private void SelectEncounterSlot(long selected)
    {
        if (_refreshingEncounterSlots || selected < 0 || selected >= _encounterSlotDraft.Count) return;
        NativeWildEncounterSlot slot = _encounterSlotDraft[(int)selected];
        SelectSpecies(_encounterSpecies, slot.Species);
        _encounterMinLevel.Value = slot.MinLevel;
        _encounterMaxLevel.Value = slot.MaxLevel;
        _encounterWeight.Value = slot.Weight;
    }

    private void SaveEncounterSlot()
    {
        int species = _encounterSpecies.GetSelectedId();
        if (species <= 0) return;
        var slot = new NativeWildEncounterSlot((ushort)species, (byte)_encounterMinLevel.Value,
            (byte)_encounterMaxLevel.Value, (int)_encounterWeight.Value);
        int selected = _encounterSlotList.GetSelectedItems().FirstOrDefault(-1);
        if (selected >= 0 && selected < _encounterSlotDraft.Count) _encounterSlotDraft[selected] = slot;
        else _encounterSlotDraft.Add(slot);
        RefreshEncounterSlots();
        if (_encounterSlotDraft.Count > 0) _encounterSlotList.Select(Math.Min(selected < 0 ? _encounterSlotDraft.Count - 1 : selected, _encounterSlotDraft.Count - 1));
    }

    private void AddEncounterSlot()
    {
        int total = _encounterSlotDraft.Sum(slot => slot.Weight);
        _encounterSlotDraft.Add(new NativeWildEncounterSlot((ushort)SpeciesId.Treecko, 5, 5, Math.Clamp(100 - total, 1, 100)));
        RefreshEncounterSlots();
        _encounterSlotList.Select(_encounterSlotDraft.Count - 1);
    }

    private void MoveEncounterSlot(int direction)
    {
        int selected = _encounterSlotList.GetSelectedItems().FirstOrDefault(-1);
        int next = selected + direction;
        if (selected < 0 || next < 0 || next >= _encounterSlotDraft.Count) return;
        (_encounterSlotDraft[selected], _encounterSlotDraft[next]) = (_encounterSlotDraft[next], _encounterSlotDraft[selected]);
        RefreshEncounterSlots();
        _encounterSlotList.Select(next);
    }

    private void RemoveEncounterSlot()
    {
        int selected = _encounterSlotList.GetSelectedItems().FirstOrDefault(-1);
        if (selected < 0 || selected >= _encounterSlotDraft.Count) return;
        _encounterSlotDraft.RemoveAt(selected);
        RefreshEncounterSlots();
        if (_encounterSlotDraft.Count > 0) _encounterSlotList.Select(Math.Min(selected, _encounterSlotDraft.Count - 1));
    }

    private void ApplyEncounterDraft()
    {
        if (_source is not { } source || _encounterMapId is not { } mapId) return;
        NativeMap? map = source.Project.Maps.FirstOrDefault(item => item.Id == mapId);
        if (map is null) return;
        NativeEncounterMethod method = (NativeEncounterMethod)_encounterMethod.GetSelectedId();
        NativeWildEncounterTable? edited = _encounterSlotDraft.Count == 0 ? null :
            new NativeWildEncounterTable(method, (int)_encounterRate.Value, _encounterSlotDraft.ToArray());
        NativeProject draft = ForgeWorkspace.SetEncounterTable(source.Project, mapId, method, edited);
        var validation = ForgeWorkspace.Validate(source with { Project = draft });
        var existing = ForgeWorkspace.Validate(source);
        var introduced = validation.Where(issue => !existing.Contains(issue)).ToArray();
        if (introduced.Length > 0)
        {
            ShowDiagnostics(introduced);
            _encounterNotice.Text = Tr("The shared validator found issues; adjust the ordered slots and weights.");
            return;
        }
        Commit(draft);
        _encounterDialog.Hide();
    }

    private static void SelectSpecies(OptionButton picker, ushort species)
    {
        int index = picker.GetItemIndex(species);
        if (index >= 0) picker.Select(index);
    }
}
