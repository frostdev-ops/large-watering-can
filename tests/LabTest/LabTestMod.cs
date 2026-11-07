using System.Text.Json.Nodes;
using Kiln;

namespace LargeWateringCan.LabTest;

/// <summary>Runs the Large Watering Can's commands as a spawned player character and drains its cans the way pouring
/// does (a raw write of the can's water). Boot 1 also leaves a filled Large Watering Can in a saved chest; boot 2 finds
/// it still full, and no refill left over from the session.</summary>
public sealed class LabTestMod : Mod
{
    private const string Me = "lwc-labtest";
    private const string Lwc = "large-watering-can.large-watering-can";
    private int _pass, _fail;

    private bool Check(bool ok, string what)
    {
        if (ok) { _pass++; Log.Info($"{Me}: PASS {what}"); }
        else { _fail++; Log.Error($"{Me}: FAIL {what}"); }
        return ok;
    }

    private async Task Steps(int n)
    {
        for (var i = 0; i < n; i++) await Context.Scheduler.NextTick();
    }

    private string StateFile => Path.Combine(Context.DataDirectory, "chest.json");

    public override void OnLoad() => _ = Run().ContinueWith(t =>
    {
        if (t.Exception != null) Check(false, $"the test threw: {t.Exception.InnerException}");
        Log.Info($"{Me} done: {_pass} PASS, {_fail} FAIL");
    });

    private async Task Run()
    {
        Directory.CreateDirectory(Context.DataDirectory);
        for (var i = 0; i < 240 && !(Spawn.WorldRunning && Items.All.Count > 0); i++) await Steps(25);
        await Steps(50);
        var lwc = Items.Lookup(Lwc);
        if (!Check(lwc is not null, $"the Large Watering Can is in the item catalog by name: {lwc?.Id}")) return;
        if (File.Exists(StateFile)) await AfterRestart(lwc!.Id);
        else await Fresh(lwc!.Id);
    }

    private async Task<EntityId> Give(EntityId to, ItemId item)
    {
        var r = await Items.Give(to, item, 1, options: GiveOptions.NoMerge);
        await Steps(3);
        return r.Changes.Count > 0 ? Items.Read(to)?.Slots.FirstOrDefault(s => s.Slot == r.Changes[0].Slot)?.ItemEntity ?? EntityId.None : EntityId.None;
    }

    private async Task<CommandResult> Run(EntityId who, string line)
    {
        var r = Commands.Execute(CommandSource.ForPlayer(who, "lab character"), line);
        await Steps(6);   // an async command (fill) finishes a step or two later
        return r;
    }

    private async Task Fresh(ItemId lwc)
    {
        var anchor = Spawn.FindByName("FlameAltar", max: 1).Select(Spawn.Inspect).FirstOrDefault()?.Position;
        if (!Check(anchor is not null, "an altar to stand next to")) return;
        var f = await Spawn.Entity("1_Player", anchor!.Value with { X = anchor.Value.X + 6 }, 0, new SpawnOptions { Tag = Me, Flags = SpawnFlags.Transient });
        for (var i = 0; i < 100 && Items.Read(f) is not { Initialized: true }; i++) await Steps(1);
        var gameCan = Items.Lookup("Tool_T1_WateringCan")!.Id;
        var mine = await Give(f, lwc);
        var theirs = await Give(f, gameCan);
        if (!Check(!mine.IsNone && !theirs.IsNone, $"a lab character {f} holds a Large Watering Can {mine} and the game's can {theirs}")) return;
        Check(Items.Fuel.Read(mine) is { Units: 0 } m && m.Max > 6400, $"the Large Watering Can starts empty and holds more: {Items.Fuel.Read(mine)}");

        var r = await Run(f, "/watercan fill");
        Check(!r.Denied && r.Error is null && Items.Fuel.Read(mine)!.Value.IsFull, $"/watercan fill: {r} -> {Items.Fuel.Read(mine)}");
        Check(Items.Fuel.Read(theirs)?.Units == 0, $"the game's can is left alone (gameContainersToo off): {Items.Fuel.Read(theirs)}");

        Rules.Simulate(f);   // a lab character, not a joined player: its rules apply like a player's
        r = await Run(f, "/watercan refill on");
        Check(r.Ok && Rules.Of(f).Water is not null, $"/watercan refill on: {string.Join(" ", r.Output)} {r.Error}; rules: {Rules.Of(f)}");
        await Steps(3);
        var max = Items.Fuel.Read(mine)!.Value.Max;
        int full = 0;
        for (var i = 0; i < 10; i++)
        {
            World.TryWrite(mine, "Fuel", 8, max - 128 * (i + 1));   // what one pour takes, more each time
            await Steps(1);
            if (Items.Fuel.Read(mine)!.Value.IsFull) full++;
        }
        Check(full == 10, $"auto-refill: drained 10 times, full again at the next step each time: {full}");
        Check(Items.Fuel.Read(theirs)?.Units == 0, $"and only the Large Watering Can: the game's can {Items.Fuel.Read(theirs)}");
        r = await Run(f, "/watercan refill off");
        Check(r.Ok && Rules.Of(f).Water is null, $"/watercan refill off: {string.Join(" ", r.Output)} {r.Error}");
        World.TryWrite(mine, "Fuel", 8, 1000);
        await Steps(3);
        Check(Items.Fuel.Read(mine)?.Units == 1000, $"refill off: a drain stays: {Items.Fuel.Read(mine)}");

        // a full Large Watering Can in a saved chest for the restart
        foreach (var e in Items.FindInventories(InventoryKinds.Containers))
            if (Items.Read(e) is { Initialized: true } c && c.Slots.Count(s => s.IsEmpty) >= 2 && Spawn.Inspect(e)?.TemplateName?.Contains("Storage") == true)
            {
                var can = await Give(e, lwc);
                var fill = await Items.Fuel.FillAll(e, lwc);
                Check(fill.Ok && Items.Fuel.Read(can)!.Value.IsFull, $"a full Large Watering Can left in chest {e}: {Items.Fuel.Read(can)}");
                File.WriteAllText(StateFile, new JsonObject { ["chest"] = e.Value }.ToJsonString());
                Log.Info($"{Me}: INFO READY restart: stop the lab (it saves) and start it again");
                break;
            }
        Rules.Simulate(f, false);
        Spawn.Destroy(f);
    }

    private void Info(string s) => Log.Info($"{Me}: INFO {s}");

    private async Task AfterRestart(ItemId lwc)
    {
        var chest = new EntityId(JsonNode.Parse(File.ReadAllText(StateFile))!["chest"]!.GetValue<uint>());
        await Steps(25);
        var slot = Items.Read(chest)?.Slots.FirstOrDefault(s => s.Item == lwc);
        Check(slot is not null && Items.Fuel.Read(slot.ItemEntity)!.Value.IsFull, $"after the restart the Large Watering Can is still full: {(slot is null ? "missing" : Items.Fuel.Read(slot.ItemEntity))}");
        Check(!Rules.Active.Any(r => r.Label == "watercan refill"), "no auto-refill is left from the last session");
        if (slot is not null) await Items.TakeSlot(chest, slot);
        File.Delete(StateFile);
    }
}
