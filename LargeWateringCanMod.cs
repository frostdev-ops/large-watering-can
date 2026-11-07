using Kiln;

namespace LargeWateringCan;

/// <summary>Server settings, in kiln/config/large-watering-can.json. Capacity and fill speed apply when the mod loads: restart the
/// server (or <c>kiln reload large-watering-can</c>) after an edit.</summary>
public sealed class Settings
{
    [Comment("Charges the Large Watering Can holds. The game's Watering Can holds 100. At most 1023: the game sends players a can's water as charges x 64 in a 16-bit number, so a bigger can would show full until it was down to 1023."),
     Range(1, 1023), RequiresRestart]
    public int Capacity { get; set; } = 1000;

    [Comment("How fast the Large Watering Can fills and pours, as a multiple of the game's can (about 10 charges a second). The game has one rate for both, so watering is faster too."),
     Range(0.25, 8), RequiresRestart]
    public double FillSpeed { get; set; } = 4;

    [Comment("Also make the game's own Watering Can, Water Pouch and Portable Water Pump fill FillSpeed times as fast (the Watering Can pours faster too). /watercan fill and auto-refill then fill them too."),
     RequiresRestart]
    public bool GameContainersToo { get; set; }

    [Comment("Auto-refill for players who join: their cans refill as fast as they pour, so they never run dry. Each player can turn it on or off for themselves with /watercan refill on|off (until they leave).")]
    public bool AutoRefill { get; set; }

    [Comment("Let every player use /watercan. Off: only admins. A permissions rule on the node large-watering-can.command.watercan can still deny it to someone.")]
    public bool CommandsForEveryone { get; set; }
}

public sealed class LargeWateringCanMod : Mod
{
    private const string Blacksmith = "0x41bf48ce";   // the workshop NPC_Crafter_Blacksmith01
    private const string BlockName = "large-watering-can";

    // the game's own water containers and the water one step of filling or pouring moves (their "Volume")
    private static readonly (string Item, int Volume)[] GameContainers =
    [
        ("Tool_T1_WateringCan", 32), ("Tool_Water_Pouch_Refillable", 16), ("Tool_T3_Channelled_Water_Hose_Tool", 128),
    ];

    private ModConfig<Settings> _config = null!;
    private readonly Dictionary<EntityId, RuleSet> _refill = new();   // auto-refill per player (Kiln.Rules: ends when they leave)
    private readonly HashSet<EntityId> _optedOut = new();            // players who turned the server's auto-refill off

    private Settings S => _config.Value;

    public override void OnLoad()
    {
        _config = Config.Register<Settings>();
        var settings = S;
        Blocks.Define(BlockName, new ItemBlock
        {
            Name = "Large Watering Can",
            Description = $"A watering can that holds {settings.Capacity} charges of water.",
            Kind = ItemKind.WateringCan,
            Holds = settings.Capacity,
            Flow = settings.FillSpeed,
            Recipe = new RecipeBlock
            {
                Station = Blacksmith,   // where the game's Watering Can is made, from 6 scrap metal, 4 charcoal and 1 coal powder
                Needs = { ["Material_T1_Metal_Scraps"] = 10, ["Material_T1_Charcoal"] = 6, ["Material_T1_Coal_Powder"] = 2 },
            },
        });
        Log.Info($"Large Watering Can: holds {settings.Capacity} charges, fills {settings.FillSpeed}x" +
                 (settings.GameContainersToo ? "; the game's water containers too" : "") +
                 $"; auto-refill {(settings.AutoRefill ? "on" : "off")} by default; /watercan for {(settings.CommandsForEveryone ? "everyone" : "admins")}");
        if (settings.GameContainersToo)
            Content.OnReady(_ =>
            {
                foreach (var (item, volume) in GameContainers)
                    Content.ItemData.Get(item)?.Config("Volume").Set((long)Math.Max(1, Math.Round(volume * settings.FillSpeed)));
            });
        // A dedicated server has its players now; a game client loads the mod in its menu and hosts worlds later.
        if (settings.AutoRefill && Players.Available && Game.IsTickThread)
            foreach (var p in Players.All) Refill(p.Entity, true);
    }

    [Subscribe]
    private void OnJoined(PlayerJoinedEvent e)
    {
        if (S.AutoRefill && !_optedOut.Contains(e.Player.Entity)) Refill(e.Player.Entity, true);
    }

    // Session only. A player's rule set ends by itself when they leave (Kiln.Rules), so this only forgets them.
    [Subscribe]
    private void OnLeft(PlayerLeftEvent e)
    {
        _refill.Remove(e.Player.Entity);
        _optedOut.Remove(e.Player.Entity);
    }

    // A hosted world closes (on a game client): its players go with it; the next world starts over.
    [Subscribe]
    private void OnStopping(ServerStoppingEvent e)
    {
        _refill.Clear();
        _optedOut.Clear();
    }

    /// <summary>The containers /watercan acts on: the Large Watering Can, and with gameContainersToo the game's three.</summary>
    private string[] Containers() =>
        [$"{Context.Info.Id}.{BlockName}", .. S.GameContainersToo ? GameContainers.Select(c => c.Item) : []];

    // Auto-refill is a Kiln.Rules water rule on one player: their cans are full again after every pour.
    private void Refill(EntityId p, bool on)
    {
        if (_refill.Remove(p, out var old)) old.Dispose();
        if (on) _refill[p] = Rules.Apply(p, new PlayerRules { Water = WaterRule.KeepFull(Containers()) }, label: "watercan refill");
    }

    private string RefillState(EntityId p) =>
        _refill.TryGetValue(p, out var r) && r.Active ? "Auto-refill is on: your cans refill as fast as you pour." : "Auto-refill is off.";

    // ---------------------------------------------------------------------------------------- /watercan ------

    [Command("watercan", Description = "Large Watering Can: fill your water containers once, or auto-refill them")]
    private string Help(CommandContext c) =>
        "/watercan fill: fills your water containers once. /watercan refill on|off: auto-refill for yourself. " + RefillState(c.Source.Player);

    [Command("watercan refill", Description = "says whether auto-refill is on for you")]
    private string RefillShow(CommandContext c) => RefillState(Caller(c));

    [Command("watercan refill on", Description = "auto-refill on for yourself, until you leave")]
    private string RefillOn(CommandContext c)
    {
        var p = Caller(c);
        _optedOut.Remove(p);
        Refill(p, true);
        return RefillState(p);
    }

    [Command("watercan refill off", Description = "auto-refill off for yourself, until you leave")]
    private string RefillOff(CommandContext c)
    {
        var p = Caller(c);
        _optedOut.Add(p);
        Refill(p, false);
        return RefillState(p);
    }

    [Command("watercan fill", Description = "fills your water containers once")]
    private async Task Fill(CommandContext c)
    {
        var p = Caller(c);
        var ids = Containers().Select(n => Items.Lookup(n)?.Id).OfType<ItemId>().ToList();
        var r = await Items.Fuel.FillAll(p, ids);
        if (!r.Ok) c.Fail($"could not fill: {r.Message}");
        c.Reply(r.Matched == 0 ? "You carry no water container this fills." : $"Filled {r.Changed} of {r.Matched} water container(s); the rest were full.");
    }

    // The player who ran it, after the server's rules: admins only unless commandsForEveryone.
    private EntityId Caller(CommandContext c)
    {
        if (!S.CommandsForEveryone && !c.Source.IsAdmin) c.Fail("/watercan is for admins on this server");
        if (!c.Source.IsPlayer) c.Fail("run it as a player in game: it acts on that player's containers");
        if (!Items.Fuel.Available) c.Fail("this server's Kiln can't change water (update Kiln)");
        return c.Source.Player;
    }
}
