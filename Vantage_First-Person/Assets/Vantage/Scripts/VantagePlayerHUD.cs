using CoverShooter;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vantage
{
    /// <summary>
    /// The player's HUD, built in code at start-up (uGUI) and added by VantageThirdPersonPlayer.
    /// Kept to what the player acts on, without boxes or labels:
    /// - bottom-left: health number and bar (a trailing layer shows the damage just taken, a tick marks how far
    ///   health regenerates);
    /// - bottom-right: weapon, loaded rounds and reserve;
    /// - top-centre: level, its name and one pip per enemy on the level (dark when killed);
    /// - centre: the aimed-at enemy's health, a kill marker, pickup notices and messages, a level-cleared banner and
    ///   the "[E]" prompt of whatever console the player stands at;
    /// - top-centre under the level: the goal of the moment (find a weapon, lockdown, reach the helipad …) and the
    ///   coins found, once there is one;
    /// - full screen: damage flash, low-health vignette, the death screen and the end screen (time, deaths, coins,
    ///   achievements);
    /// - the goal arrow (VantageGoalArrow): over the next goal, or at the screen edge pointing to it.
    /// </summary>
    public class VantagePlayerHUD : MonoBehaviour
    {
        [Tooltip("Below this fraction of max health the health turns red and the screen edges pulse.")]
        [Range(0, 1)] public float CriticalHealth = 0.3f;

        private const int MaxPips = 16;
        private const float Margin = 56f;

        private CharacterMotor motor;
        private CharacterHealth health;
        private VantageThirdPersonPlayer player;
        private VantageFireGuard fireGuard;
        private RectTransform canvas, hud;

        private TMP_Text hp, ammo, reserve, weapon, levelNumber, levelName, hint, noticeText, bannerTitle, bannerSub, death, deathSub;
        private TMP_Text prompt, coins, endTitle, endStats, endAgain, warning, grenades, grenadeHint;
        private int shownGrenades = -1;
        private string shownGrenadeHint;
        private float warningFirstAt = -1f;

        /// <summary>The ring warning ("sentries above") is on screen.</summary>
        public bool WarningVisible { get; private set; }
        private Image hpFill, hpTrail, regenCap, targetFill, targetTrail, flash, vignette, deathBackground, endBackground;
        private string shownPrompt, shownHint;
        private int shownCoins = -1;
        private float wonAt = -1f;
        private RectTransform kill, target;
        private readonly Image[] pips = new Image[MaxPips];

        private float trail = 1f, targetTrailValue = 1f;
        private float noticeUntil = -1f, bannerAt = -10f, killAt = -10f, targetSeen = -10f, deathTime = -1f;

        // Last values written, so strings are only built when something changed (no garbage every frame).
        private int shownHp = int.MinValue, shownLoaded = int.MinValue, shownReserve = int.MinValue, shownLevel = -2, levelTotal;
        private BaseGun shownGun;
        private GameObject targetObject;
        private CharacterHealth targetHealth;
        private VantageTowerLevels levels;

        #region Life cycle

        private void Awake()
        {
            motor = GetComponent<CharacterMotor>();
            health = GetComponent<CharacterHealth>();
            player = GetComponent<VantageThirdPersonPlayer>();
            fireGuard = GetComponent<VantageFireGuard>();
            build();
        }

        private void OnEnable()
        {
            VantageEvents.EnemyKilled += onEnemyKilled;
            VantageEvents.WeaponPickedUp += onWeaponPickedUp;
            VantageEvents.Message += onMessage;
            VantageEvents.CoinCollected += onCoin;
            VantageEvents.GameWon += onWon;
            VantageIntro.Finished += onIntroFinished;
        }

        private void OnDisable()
        {
            VantageEvents.EnemyKilled -= onEnemyKilled;
            VantageEvents.WeaponPickedUp -= onWeaponPickedUp;
            VantageEvents.Message -= onMessage;
            VantageEvents.CoinCollected -= onCoin;
            VantageEvents.GameWon -= onWon;
            VantageIntro.Finished -= onIntroFinished;
            if (levels != null) levels.LevelCleared -= onLevelCleared;
        }

        private void OnDestroy()
        {
            if (canvas != null)
                Destroy(canvas.gameObject);
        }

        #endregion

        #region Events

        private void onEnemyKilled(string enemy, Vector3 position) => killAt = Time.time;

        private void onWeaponPickedUp(string weapon) => notice("+ " + weapon);

        private void onMessage(string text) => notice(text);

        private void onCoin(int collected, int total) => notice("+ Coin");

        private void notice(string text)
        {
            noticeText.text = VantageUI.Caps(text);
            noticeUntil = Time.time + 2.2f;
        }

        /// <summary>The end screen: the run's time, deaths, coins and the three achievements (built once).</summary>
        private void onWon()
        {
            wonAt = Time.time;
            var total = VantageCoin.Total;
            var coins = VantageRun.Coins.Count;
            var time = VantageRun.Elapsed;
            string mark(bool got) => got ? "EARNED" : "—";
            endStats.text = VantageUI.Caps(
                $"Time {(int)(time / 60)}:{(int)(time % 60):00}     Deaths {VantageRun.Deaths}     Coins {coins} / {total}\n\n" +
                $"All coins  {mark(total > 0 && coins >= total)}\n" +
                $"No deaths  {mark(VantageRun.Deaths == 0)}\n" +
                $"Under 15 minutes  {mark(time < 900f)}");
        }

        /// <summary>"LEVEL 1 CLEAR · RIFLE UNLOCKED · STAIRS OPEN" → title "LEVEL 1 CLEAR", subtitle the rest.</summary>
        private void onLevelCleared(int level)
        {
            var message = levels.Levels[level].ClearedMessage;
            if (string.IsNullOrEmpty(message)) message = $"LEVEL {level + 1} CLEAR · STAIRS OPEN";
            banner(message);
        }

        /// <summary>The intro's last objective once more when the player takes over (unless already armed).</summary>
        private void onIntroFinished(bool skipped, float at)
        {
            if (VantageRun.Weapons.Count == 0) banner("Grab the pistol · Objective · Outside the entrance");
        }

        /// <summary>Big centre banner: the text up to the first "·" as the title, the rest as the line below.</summary>
        private void banner(string message)
        {
            var parts = message.Split('·');
            bannerTitle.text = VantageUI.Caps(parts[0].Trim());
            bannerSub.text = parts.Length > 1 ? VantageUI.Caps(string.Join("  ·  ", System.Array.ConvertAll(parts, p => p.Trim()), 1, parts.Length - 1)) : "";
            bannerAt = Time.time;
        }

        #endregion

        #region Update

        private void LateUpdate()
        {
            var dead = (player != null && player.IsDead) || (motor != null && !motor.IsAlive);
            var won = wonAt >= 0;
            hud.gameObject.SetActive(!dead && !won && !VantageCinematic.Active && !VantageMainMenu.GamePaused);
            if (!dead && !won)
            {
                updateHealth();
                updateWeapon();
                updateLevel();
                updateTarget();
                updateCentre();
                updatePromptAndCoins();
            }
            updateOverlays(dead);
            updateEnd();
        }

        /// <summary>"[E] Insert the Key" while the player stands at a console; the coin count once one is found.</summary>
        private void updatePromptAndCoins()
        {
            var prompt = VantageEvents.Prompt;
            if (!ReferenceEquals(prompt, shownPrompt))
            {
                shownPrompt = prompt;
                this.prompt.text = prompt == null ? "" : VantageUI.Caps("[E]  " + prompt);
            }
            // Grenades (2026-11-25): the count above the weapon once found, the how-to until the first throw.
            var grenades = VantageRun.Grenades;
            if (grenades != shownGrenades)
            {
                shownGrenades = grenades;
                this.grenades.text = grenades > 0 || VantageRun.GrenadeTaught ? VantageUI.Caps(grenades > 0 ? $"[G]  Grenades {grenades}" : "Grenades 0") : "";
                this.grenades.color = grenades > 0 ? Color.white : Muted;
            }
            var hint = prompt == null ? VantageGrenades.Hint : null;
            if (!ReferenceEquals(hint, shownGrenadeHint))
            {
                shownGrenadeHint = hint;
                grenadeHint.text = hint == null ? "" : VantageUI.Caps(hint);
            }
            var coins = VantageRun.Coins.Count;
            if (coins != shownCoins)
            {
                shownCoins = coins;
                this.coins.text = coins == 0 ? "" : VantageUI.Caps($"Coins {coins} / {VantageCoin.Total}");
            }
        }

        private void updateEnd()
        {
            var a = wonAt < 0 ? 0f : Mathf.Clamp01((Time.time - wonAt) / 1.2f);
            endBackground.color = new Color(0, 0, 0, 0.8f * a);
            endTitle.color = new Color(1, 1, 1, a);
            endStats.color = new Color(Accent.r, Accent.g, Accent.b, a);
            endAgain.color = new Color(1, 1, 1, 0.6f * a * (0.6f + 0.4f * Mathf.Sin(Time.time * 3f)));
        }

        private void updateHealth()
        {
            if (health == null)
                return;

            var fraction = Mathf.Clamp01(health.Health / Mathf.Max(1f, health.MaxHealth));
            var critical = fraction <= CriticalHealth;
            var hp = Mathf.CeilToInt(health.Health);
            if (hp != shownHp) { shownHp = hp; this.hp.text = hp.ToString(); }
            this.hp.color = critical ? Danger : Color.white;

            hpFill.fillAmount = fraction;
            hpFill.color = critical ? Danger : Color.white;
            // The trail waits a moment after a hit, then catches up: shows how much that hit cost.
            trail = fraction >= trail ? fraction : Time.time - lastDamage > 0.6f ? Mathf.MoveTowards(trail, fraction, Time.deltaTime * 0.8f) : trail;
            hpTrail.fillAmount = trail;

            if (player != null)
            {
                regenCap.rectTransform.anchorMin = regenCap.rectTransform.anchorMax = new Vector2(player.RegenCap, 0.5f);
                var regenerating = Time.time - lastDamage > player.RegenDelay && fraction < player.RegenCap;
                regenCap.color = regenerating ? Color.Lerp(Muted, Color.white, Mathf.PingPong(Time.time * 2f, 1f)) : Muted;
            }
        }

        private float lastDamage => player != null ? player.LastDamageTime : -100f;

        private void updateWeapon()
        {
            if (motor == null)
                return;

            var gun = motor.IsEquipped ? motor.Weapon.Gun : null;
            if (gun == null)
            {
                if (shownGun != null || shownLoaded != -1)
                {
                    shownGun = null;
                    shownLoaded = -1;
                    shownReserve = int.MinValue;
                    ammo.text = "";
                    this.reserve.text = "";
                    weapon.text = VantageRun.Weapons.Count > 0 ? "WEAPON AWAY  ·  CLICK TO DRAW" : "NO WEAPON";
                }
                weapon.color = Muted;
                return;
            }

            var magazine = gun as Gun;
            var loaded = gun.LoadedBulletsLeft;
            var size = magazine != null ? Mathf.Max(1, magazine.MagazineSize) : Mathf.Max(1, loaded);
            var low = loaded <= Mathf.CeilToInt(size * 0.25f);

            if (loaded != shownLoaded) { shownLoaded = loaded; ammo.text = loaded.ToString(); }
            var reserve = magazine == null ? -1 : magazine.BulletInventory;
            if (reserve != shownReserve) { shownReserve = reserve; this.reserve.text = reserve < 0 ? "" : reserve >= 999 ? "/ ∞" : "/ " + reserve; }
            ammo.color = loaded == 0 ? Danger : low ? Accent : Color.white;

            // The weapon line doubles as the status line.
            string line; Color colour;
            if (motor.IsReloading) { line = "RELOADING"; colour = Color.Lerp(Accent, Color.white, Mathf.PingPong(Time.time * 3f, 1f)); }
            else if (loaded == 0) { line = "EMPTY"; colour = Danger; }
            else if (fireGuard != null && fireGuard.TooClose) { line = "TOO CLOSE TO THE WALL"; colour = Accent; }
            else { line = null; colour = Muted; }
            if (line != null) { weapon.text = line; shownGun = null; }
            else if (gun != shownGun) { shownGun = gun; weapon.text = VantageUI.Caps(gun.Name); }
            weapon.color = colour;
        }

        private void updateLevel()
        {
            var levels = VantageTowerLevels.Instance;
            if (levels != this.levels)
            {
                if (this.levels != null) this.levels.LevelCleared -= onLevelCleared;
                this.levels = levels;
                if (this.levels != null) this.levels.LevelCleared += onLevelCleared;
            }

            // The goal of the moment, most urgent first (strings are constants: nothing is built per frame).
            var unarmed = motor != null && !motor.IsEquipped && VantageRun.Weapons.Count == 0;   // not while it is only put away
            var alarm = VantageAlarm.Instance != null && VantageAlarm.Instance.Active;
            var hint = unarmed ? "FIND A WEAPON"
                     : alarm ? "LOCKDOWN  ·  CLEAR THE FLOOR"
                     : levels != null && levels.BossSpawned && !levels.BossDead ? "DESTROY THE MACHINE"
                     : levels != null && levels.AwaitingHelipad ? "REACH THE HELIPAD"
                     : levels != null && levels.Hunting ? "THE LAST HOSTILES ARE COMING FOR YOU"
                     : "";
            if (!ReferenceEquals(hint, shownHint))
            {
                shownHint = hint;
                this.hint.text = hint;
                this.hint.color = alarm && !unarmed ? Danger : Accent;
            }

            if (levels == null || levels.Current < 0)
            {
                setPips(0, 0);
                return;
            }

            if (levels.Current != shownLevel)
            {
                shownLevel = levels.Current;
                levelTotal = 0;
                if (levels.Completed)
                {
                    levelNumber.text = VantageUI.Caps("All levels clear");
                    levelName.text = VantageUI.Caps("The tower is silent");
                }
                else
                {
                    // Three levels, then the helipad finale.
                    var last = levels.Levels.Count - 1;
                    levelNumber.text = VantageUI.Caps(levels.Current < last ? $"Level {levels.Current + 1} / {last}" : "Finale");
                    levelName.text = VantageUI.Caps(levels.CurrentName);
                }
            }
            if (levels.Completed)
            {
                setPips(0, 0);
                return;
            }
            var remaining = levels.Remaining;
            levelTotal = Mathf.Max(levelTotal, remaining);
            setPips(levelTotal, remaining);
        }

        /// <summary>One pip per enemy on the level: the living ones red, the dead ones faint.</summary>
        private void setPips(int total, int alive)
        {
            total = Mathf.Min(total, MaxPips);
            const float spacing = 18f;
            for (int i = 0; i < MaxPips; i++)
            {
                var pip = pips[i];
                pip.enabled = i < total;
                if (!pip.enabled) continue;
                pip.rectTransform.anchoredPosition = new Vector2((i - (total - 1) / 2f) * spacing, -126f);
                pip.color = i < alive ? Danger : Faint;
            }
        }

        /// <summary>A small health bar under the crosshair for the enemy the player is aiming at.</summary>
        private void updateTarget()
        {
            var target = motor != null ? motor.AskForTarget() : null;
            if (target != null && target != targetObject)
            {
                targetObject = target;
                var actor = target.GetComponent<BaseActor>();
                targetHealth = actor != null && player != null && actor.Side != player.Side ? CharacterHealth.Get(target) : null;
                targetTrailValue = 1f;
            }

            if (target != null && targetHealth != null && targetHealth.Health > 0)
            {
                targetSeen = Time.time;
                var fraction = Mathf.Clamp01(targetHealth.Health / Mathf.Max(1f, targetHealth.MaxHealth));
                targetFill.fillAmount = fraction;
                targetTrailValue = Mathf.MoveTowards(Mathf.Max(targetTrailValue, fraction), fraction, Time.deltaTime * 0.8f);
                targetTrail.fillAmount = targetTrailValue;
            }
            var alpha = Mathf.Clamp01(1f - (Time.time - targetSeen - 0.8f) / 0.3f);
            this.target.gameObject.SetActive(alpha > 0f);
            this.target.localScale = new Vector3(1f, alpha, 1f);
        }

        private void updateCentre()
        {
            // Kill marker: a quick X at the crosshair.
            var k = (Time.time - killAt) / 0.4f;
            kill.gameObject.SetActive(k < 1f);
            if (k < 1f)
                kill.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, Mathf.Min(1f, k * 3f)) * (1f - 0.2f * k);

            noticeText.color = new Color(Accent.r, Accent.g, Accent.b, Mathf.Clamp01((noticeUntil - Time.time) / 0.4f));

            // Banner: fades in, holds, fades out.
            var b = Time.time - bannerAt;
            var bannerAlpha = Mathf.Clamp01(b / 0.25f) * Mathf.Clamp01((3.5f - b) / 0.6f);
            bannerTitle.color = new Color(1, 1, 1, bannerAlpha);
            bannerSub.color = new Color(Accent.r, Accent.g, Accent.b, bannerAlpha);

            updateRingWarning();
        }

        /// <summary>"Sentries above" while the player is in the ring's warning band or kill zone; it flashes the first time.</summary>
        private void updateRingWarning()
        {
            var ring = VantageBoundary.Instance;
            var warn = ring != null && !VantageCinematic.Active
                       && (ring.PlayerZone == VantageBoundary.Zone.Warning || ring.PlayerZone == VantageBoundary.Zone.Kill);
            WarningVisible = warn;
            if (warn && warningFirstAt < 0f) warningFirstAt = Time.time;
            var flashing = warn && Time.time - warningFirstAt < 1.5f;
            var alpha = !warn ? 0f : flashing ? 0.5f + 0.5f * Mathf.Sign(Mathf.Sin(Time.time * 18f)) : 0.9f;
            warning.color = new Color(Danger.r, Danger.g, Danger.b, alpha);
        }

        private void updateOverlays(bool dead)
        {
            var flashTime = player != null ? player.DamageFlashTime : 0.35f;
            var flash = Mathf.Clamp01(1f - (Time.time - lastDamage) / Mathf.Max(0.01f, flashTime));
            this.flash.color = new Color(Danger.r, 0f, 0f, 0.22f * flash);

            var fraction = health != null ? health.Health / Mathf.Max(1f, health.MaxHealth) : 1f;
            var pulse = !dead && fraction <= CriticalHealth ? 0.45f + 0.3f * Mathf.Sin(Time.time * 5f) : 0f;
            vignette.color = new Color(Danger.r, 0.02f, 0.02f, Mathf.Max(pulse, 0.55f * flash));

            if (dead && deathTime < 0)
                deathTime = Time.time;
            var deathAlpha = deathTime < 0 ? 0f : Mathf.Clamp01((Time.time - deathTime) / 0.8f);
            deathBackground.color = new Color(0, 0, 0, 0.75f * deathAlpha);
            death.color = new Color(Danger.r, Danger.g, Danger.b, deathAlpha);
            deathSub.color = new Color(1, 1, 1, 0.6f * deathAlpha);
        }

        #endregion

        #region Building

        private static Color Accent => VantageUI.Accent;
        private static Color Danger => VantageUI.Danger;
        private static Color Muted => VantageUI.Muted;
        private static Color Faint => VantageUI.Faint;

        private void build()
        {
            canvas = VantageUI.Canvas("VANTAGE HUD", 50);
            vignette = VantageUI.Image(VantageUI.Stretch("Low Health Vignette", canvas), Color.clear, VantageUI.Vignette);
            flash = VantageUI.Image(VantageUI.Stretch("Damage Flash", canvas), Color.clear);
            hud = VantageUI.Stretch("HUD", canvas);
            // The goal arrow (2026-11-16) lives under the HUD root, so it hides with it.
            var arrow = GetComponent<VantageGoalArrow>();
            if (arrow == null) arrow = gameObject.AddComponent<VantageGoalArrow>();
            arrow.Build(hud);
            // The robot / boss health bar (2026-11-23), bottom-centre, also under the HUD root.
            var bossBar = GetComponent<VantageBossBar>();
            if (bossBar == null) bossBar = gameObject.AddComponent<VantageBossBar>();
            bossBar.Build(hud);

            if (GetComponent<VantageVoice>() == null) gameObject.AddComponent<VantageVoice>();
            // The objective, the tutorial card, the medkit and grenade markers (2026-11-30).
            var guide = GetComponent<VantageGuide>();
            if (guide == null) guide = gameObject.AddComponent<VantageGuide>();
            guide.Build(hud);
            var tutorial = GetComponent<VantageTutorial>();
            if (tutorial == null) tutorial = gameObject.AddComponent<VantageTutorial>();
            tutorial.Build(hud);
            var markers = GetComponent<VantageItemMarkers>();
            if (markers == null) markers = gameObject.AddComponent<VantageItemMarkers>();
            markers.Build(hud);

            // Soft shading behind the corner clusters keeps them readable on bright walls and sky.
            VantageUI.Image(VantageUI.Rect("Shade", hud, Vector2.zero, new Vector2(-260, -170), new Vector2(980, 440)), new Color(0, 0, 0, 0.4f), VantageUI.Shade);
            VantageUI.Image(VantageUI.Rect("Shade", hud, new Vector2(1, 0), new Vector2(260, -170), new Vector2(980, 440)), new Color(0, 0, 0, 0.4f), VantageUI.Shade);
            VantageUI.Image(VantageUI.Rect("Shade", hud, new Vector2(0.5f, 1), new Vector2(0, 150), new Vector2(1100, 420)), new Color(0, 0, 0, 0.3f), VantageUI.Shade);

            // Health, bottom-left.
            var bl = Vector2.zero;
            hp = VantageUI.Text(hud, "Health", 64, TextAlignmentOptions.BottomLeft, bl, new Vector2(Margin, Margin + 10), new Vector2(200, 70));
            hpFill = VantageUI.Bar(hud, "Health Bar", bl, new Vector2(Margin, Margin), new Vector2(320, 6), Color.white, out hpTrail);
            regenCap = VantageUI.Image(VantageUI.Rect("Regen Limit", hpFill.transform.parent, new Vector2(0.6f, 0.5f), Vector2.zero, new Vector2(2, 14)), Muted);
            regenCap.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Weapon, bottom-right.
            var br = new Vector2(1, 0);
            reserve = VantageUI.Text(hud, "Reserve", 30, TextAlignmentOptions.BottomLeft, br, new Vector2(-Margin, Margin + 4), new Vector2(90, 40));
            reserve.color = Muted;
            ammo = VantageUI.Text(hud, "Ammo", 76, TextAlignmentOptions.BottomRight, br, new Vector2(-Margin - 96, Margin - 6), new Vector2(200, 90));
            weapon = VantageUI.Text(hud, "Weapon", 26, TextAlignmentOptions.BottomRight, br, new Vector2(-Margin, Margin + 84), new Vector2(500, 32));
            grenades = VantageUI.Text(hud, "Grenades", 24, TextAlignmentOptions.BottomRight, br, new Vector2(-Margin, Margin + 118), new Vector2(500, 30));

            // Level, top-centre.
            var tc = new Vector2(0.5f, 1);
            levelNumber = VantageUI.Text(hud, "Level Number", 24, TextAlignmentOptions.Top, tc, new Vector2(0, -34), new Vector2(600, 30));
            levelNumber.color = Accent;
            levelName = VantageUI.Text(hud, "Level Name", 40, TextAlignmentOptions.Top, tc, new Vector2(0, -58), new Vector2(900, 46));
            for (int i = 0; i < MaxPips; i++)
            {
                pips[i] = VantageUI.Image(VantageUI.Rect("Enemy", hud, tc, Vector2.zero, new Vector2(9, 9)), Faint, VantageUI.Pixel);
                pips[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
                pips[i].rectTransform.localEulerAngles = new Vector3(0, 0, 45);
            }
            hint = VantageUI.Text(hud, "Hint", 24, TextAlignmentOptions.Top, tc, new Vector2(0, -144), new Vector2(900, 30));
            hint.color = Accent;
            coins = VantageUI.Text(hud, "Coins", 22, TextAlignmentOptions.Top, tc, new Vector2(0, -176), new Vector2(600, 28));
            coins.color = new Color(1f, 0.82f, 0.35f);

            // Centre.
            var c = new Vector2(0.5f, 0.5f);
            target = VantageUI.Rect("Target", hud, c, new Vector2(0, -46), new Vector2(110, 4));
            targetFill = VantageUI.Bar(target, "Target Health", c, Vector2.zero, new Vector2(110, 4), Danger, out targetTrail);
            kill = VantageUI.Rect("Kill Marker", hud, c, Vector2.zero, new Vector2(30, 30));
            foreach (var angle in new[] { 45f, -45f })
                VantageUI.Image(VantageUI.Rect("Stroke", kill, c, Vector2.zero, new Vector2(3, 30)), Danger, VantageUI.Pixel).rectTransform.localEulerAngles = new Vector3(0, 0, angle);
            noticeText = VantageUI.Text(hud, "Pickup", 34, TextAlignmentOptions.Center, new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(900, 50));
            noticeText.color = Color.clear;
            bannerTitle = VantageUI.Text(hud, "Banner", 72, TextAlignmentOptions.Center, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1400, 90));
            bannerSub = VantageUI.Text(hud, "Banner Detail", 28, TextAlignmentOptions.Center, new Vector2(0.5f, 0.7f), new Vector2(0, -62), new Vector2(1400, 40));
            bannerTitle.color = bannerSub.color = Color.clear;
            prompt = VantageUI.Text(hud, "Prompt", 30, TextAlignmentOptions.Center, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(900, 40));
            grenadeHint = VantageUI.Text(hud, "Grenade Hint", 28, TextAlignmentOptions.Center, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(1100, 40));
            grenadeHint.color = Accent;
            warning = VantageUI.Text(hud, "Ring Warning", 34, TextAlignmentOptions.Center, new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(1200, 46));
            warning.text = VantageUI.Caps("Sentries above: get back to the tower");
            warning.color = Color.clear;

            // Death screen.
            deathBackground = VantageUI.Image(VantageUI.Stretch("Death Background", canvas), Color.clear);
            death = VantageUI.Text(canvas, "Death", 120, TextAlignmentOptions.Center, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(1400, 140));
            death.text = VantageUI.Caps("Signal lost");
            deathSub = VantageUI.Text(canvas, "Death Detail", 30, TextAlignmentOptions.Center, new Vector2(0.5f, 0.55f), new Vector2(0, -96), new Vector2(1400, 40));
            deathSub.text = "RESTARTING";
            death.color = deathSub.color = Color.clear;

            // End screen.
            endBackground = VantageUI.Image(VantageUI.Stretch("End Background", canvas), Color.clear);
            endTitle = VantageUI.Text(canvas, "End Title", 110, TextAlignmentOptions.Center, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(1600, 130));
            endTitle.text = VantageUI.Caps("The tower is silent");
            endStats = VantageUI.Text(canvas, "End Stats", 34, TextAlignmentOptions.Top, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 260));
            endAgain = VantageUI.Text(canvas, "End Again", 26, TextAlignmentOptions.Center, new Vector2(0.5f, 0.18f), Vector2.zero, new Vector2(1000, 40));
            endAgain.text = VantageUI.Caps("Enter: play again   Esc: main menu");
            endTitle.color = endStats.color = endAgain.color = Color.clear;
        }

        #endregion
    }
}
