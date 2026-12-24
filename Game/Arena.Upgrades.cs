// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

namespace SmashTV;

internal enum Upgrade { Armour, Speed, FireRate, Capacity, Magnet, Drones }

internal sealed partial class Arena
{
    public static int MaxRank(Upgrade type) => type == Upgrade.Drones ? 1 : 3;
    private readonly int[] m_ranks = new int[Enum.GetValues<Upgrade>().Length];
    private int m_reloadRemainder;
    public int Armour { get; private set; }
    public bool HasChip { get; private set; }
    public int Rank(Upgrade type) => m_ranks[(int)type];
    public bool CanUpgrade(Upgrade type) => Rank(type) < MaxRank(type);

    public static int Benefit(Upgrade type, int rank) => type switch
    {
        Upgrade.Speed => rank * 10,
        Upgrade.FireRate => rank == MaxRank(type) ? 50 : rank * 15,
        Upgrade.Capacity => rank * 20,
        Upgrade.Magnet => rank switch { 0 => 16, 1 => 20, 2 => 35, _ => 50 },
        _ => rank
    };

    public bool Install(Upgrade type)
    {
        if (!LeavingRoom || !HasChip || !CanUpgrade(type)) return false;
        HasChip = false;
        m_ranks[(int)type]++;
        Play("reload");
        return true;
    }

    private void ResetUpgrades()
    {
        Array.Clear(m_ranks);
        Armour = 0;
        DisplayedArmour = ChipFade = 0;
        HasChip = false;
        m_reloadRemainder = 0;
    }

    private void EquipUpgrades()
    {
        Armour = Rank(Upgrade.Armour);
        // Temporary helpers keep their own deadlines across room transitions.
        m_supportFireUntil = 0;
        Helpers.RemoveAll(static drone => drone.IsPermanent);
        if (Rank(Upgrade.Drones) > 0)
            Helpers.Add(new HelperDrone(Player, Aim, Tick) { Expires = int.MaxValue });
    }
}
