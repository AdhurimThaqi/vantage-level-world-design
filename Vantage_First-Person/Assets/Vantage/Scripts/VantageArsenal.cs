using System.Collections.Generic;
using CoverShooter;
using UnityEngine;

namespace Vantage
{
    /// <summary>
    /// Makes the Cover Shooter character start unarmed (concept doc: the pistol is found, then the rifle).
    /// Weapons stay in the character's inventory data but are hidden and unusable until a WeaponPickup unlocks them.
    /// Weapon names are the names of their RightItem objects (Pistol, Rifle, Sniper).
    /// Runs before the template's scripts so they never see the locked weapons.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(CharacterInventory))]
    public class VantageArsenal : MonoBehaviour
    {
        [Tooltip("Weapons available from the start. Empty = start unarmed.")]
        public List<string> StartUnlocked = new List<string>();

        private CharacterInventory inventory;
        private CharacterMotor motor;
        private ThirdPersonController controller;
        private WeaponDescription[] all;
        private readonly List<string> unlocked = new List<string>();

        private void Awake()
        {
            inventory = GetComponent<CharacterInventory>();
            motor = GetComponent<CharacterMotor>();
            controller = GetComponent<ThirdPersonController>();
            all = inventory.Weapons;
            unlocked.AddRange(StartUnlocked);

            if (!isUnlocked(motor.Weapon))
            {
                motor.IsEquipped = false;
                motor.Weapon = WeaponDescription.Default();
            }

            refresh();
        }

        /// <summary>
        /// The player's own sounds from the sound bank, where they have clips: GUN_Pistol on the pistol, GUN_Rifle on the rifle, GUN_Empty on
        /// every gun's empty click, PLAYER_Jump on the jump. The template plays them (through VantageAudio.PlayClip);
        /// an empty event keeps the template's clip. In Start: the bank's VantageAudio wakes in Awake.
        /// </summary>
        private void Start()
        {
            var pistol = VantageAudio.Clips(VantageSounds.GunPistol);
            var rifle = VantageAudio.Clips(VantageSounds.GunRifle);
            var empty = VantageAudio.Clips(VantageSounds.GunEmpty);
            foreach (var weapon in all)
            {
                if (weapon.RightItem == null) continue;
                foreach (var sounds in weapon.RightItem.GetComponentsInChildren<GunSounds>(true))
                {
                    if (pistol != null && weapon.RightItem.name == "Pistol") sounds.Fire = pistol;
                    if (rifle != null && weapon.RightItem.name == "Rifle") sounds.Fire = rifle;
                    if (empty != null) sounds.EmptyFire = empty;
                }
            }
            var jump = VantageAudio.Clips(VantageSounds.PlayerJump);
            var character = GetComponent<CharacterSounds>();
            if (jump != null && character != null) character.Jump = jump;
        }

        /// <summary>Whether the player has picked up this gun (its RightItem name, e.g. "Rifle").</summary>
        public bool IsUnlocked(string weaponName) => unlocked.Contains(weaponName);

        public bool Unlock(string weaponName)
        {
            var index = System.Array.FindIndex(all, w => w.RightItem != null && w.RightItem.name == weaponName);
            if (index < 0)
            {
                Debug.LogWarning($"[Vantage] The character has no weapon called '{weaponName}'.");
                return false;
            }

            if (!unlocked.Contains(weaponName))
                unlocked.Add(weaponName);

            refresh();

            if (controller != null)
                controller.InputEquip(all[index]);

            return true;
        }

        /// <summary>Puts an unlocked weapon straight into the hands, without the equip animation (checkpoint restart).</summary>
        public void EquipNow(string weaponName)
        {
            var index = System.Array.FindIndex(all, w => w.RightItem != null && w.RightItem.name == weaponName);
            if (index < 0 || !unlocked.Contains(weaponName)) return;
            motor.Weapon = all[index];
            motor.IsEquipped = true;
            if (controller != null) controller.InputEquip(all[index]);
            setActive(all[index].RightItem, true);
            setActive(all[index].LeftItem, true);
            refresh();
        }

        /// <summary>
        /// The inventory only lists unlocked weapons; locked ones are hidden, holster included.
        /// </summary>
        private void refresh()
        {
            var available = new List<WeaponDescription>();

            foreach (var weapon in all)
            {
                var open = isUnlocked(weapon);
                if (open)
                    available.Add(weapon);

                var equipped = motor.IsEquipped && weapon.IsTheSame(ref motor.Weapon);
                setActive(weapon.RightHolster, open && !equipped);
                setActive(weapon.LeftHolster, open && !equipped);
                if (!open)
                {
                    setActive(weapon.RightItem, false);
                    setActive(weapon.LeftItem, false);
                    setActive(weapon.Shield, false);
                }
            }

            inventory.Weapons = available.ToArray();
        }

        private bool isUnlocked(WeaponDescription weapon)
        {
            return weapon.RightItem != null && unlocked.Contains(weapon.RightItem.name);
        }

        private static void setActive(GameObject go, bool value)
        {
            if (go != null && go.activeSelf != value)
                go.SetActive(value);
        }
    }
}
