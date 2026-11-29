using InfimaGames.LowPolyShooterPack;
using UnityEngine;

// One place where our scripts find the pack's player and its weapon.
// (The pack's game mode creates the player at startup, so everything here is looked up lazily.)
public static class PlayerRef
{
    private static CharacterBehaviour cached;

    // The pack's Character, or null if the game mode isn't ready yet
    public static CharacterBehaviour Player
    {
        get
        {
            if (cached == null)
            {
                try { cached = ServiceLocator.Current.Get<IGameModeService>().GetPlayerCharacter(); }
                catch (System.Exception) { cached = null; }
            }
            return cached;
        }
    }

    public static Transform PlayerTransform => Player != null ? Player.transform : null;

    public static bool IsRunning => Player != null && Player.IsRunning();

    // True while the player is pressing a movement key
    public static bool IsMoving => Player != null && Player.GetInputMovement().sqrMagnitude > 0.01f;

    // The weapon the player is holding right now (null if none)
    public static WeaponBehaviour EquippedWeapon
    {
        get
        {
            CharacterBehaviour p = Player;
            if (p == null) return null;
            InventoryBehaviour inv = p.GetInventory();
            return inv != null ? inv.GetEquipped() : null;
        }
    }

    // Adds spare bullets (shops and ammo pickups use this). WeaponTracker keeps the reserve.
    public static void AddReserveAmmo(int amount)
    {
        if (WeaponTracker.Instance != null) WeaponTracker.Instance.AddReserve(amount);
        else Debug.LogWarning("PlayerRef: there's no WeaponTracker in the scene, so the ammo can't be added.");
    }
}