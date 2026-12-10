// N Zone — LootItem.cs
// Loot pickups scattered on the Phnom map: weapons, ammo, medkits, armour.
using UnityEngine;

public enum LootKind { Weapon, Ammo, Medkit, Armour }

public class LootItem : MonoBehaviour
{
    public LootKind kind = LootKind.Ammo;
    public WeaponType weaponType = WeaponType.AR;
    public int amount = 30;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        var player = other.GetComponent<PlayerController>();
        var weapon = other.GetComponent<WeaponSystem>();
        if (player == null) return;
        switch (kind)
        {
            case LootKind.Weapon: weapon?.Equip(weaponType); break;
            case LootKind.Ammo: weapon?.AddAmmo(amount); break;
            case LootKind.Medkit:
                other.GetComponent<Health>()?.Heal(amount);
                break;
            case LootKind.Armour: player.AddArmour(amount); break;
        }
        Destroy(gameObject);
    }
}
