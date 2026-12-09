namespace Vantage
{
    /// <summary>
    /// Every sound event by name. The names are also the WAV file names in Assets/Audio (EVENT.wav or EVENT_NN.wav),
    /// which is how Vantage → Audio → Refresh Sound Bank fills the bank. Change a name here and in the files together.
    /// </summary>
    public static class VantageSounds
    {
        public const string AmbExterior = "AMB_Exterior_Dusk";
        public const string AmbL1 = "AMB_L1_Interior";
        public const string AmbL2 = "AMB_L2_Armory";
        public const string AmbL3 = "AMB_L3_Destroyed";
        public const string AmbHelipad = "AMB_Helipad";
        public const string AmbDebris = "AMB_Debris";
        public const string FsConcrete = "FS_Concrete";
        public const string FsMetal = "FS_Metal";
        public const string FsDirt = "FS_Dirt";
        public const string AlarmSiren = "ALARM_Siren";
        public const string ShutterSlam = "SHUTTER_Slam";
        public const string ShutterRoll = "SHUTTER_Roll";
        /// <summary>The L2 stairwell gate rolling up once the key is in and the floor is clear (the user's take, 2026-11-25).</summary>
        public const string GateOpen = "GATE_Open";
        public const string DoorOpen = "DOOR_Open";
        public const string KeyPickup = "KEY_Pickup";
        public const string KeySlotTurn = "KEYSLOT_Turn";
        public const string SentryGlint = "SENTRY_Glint";
        public const string SentryCrack = "SENTRY_Crack";
        public const string SentryWarningCall = "SENTRY_WarningCall";
        public const string VoContact = "VO_Contact";
        public const string RobotDeflect = "ROBOT_Deflect";
        public const string RobotServo = "ROBOT_Servo";
        public const string RobotTelegraph = "ROBOT_Telegraph";
        public const string DroneHum = "DRONE_Hum";
        public const string HeliRotor = "HELI_Rotor";
        public const string UiMove = "UI_Move";
        public const string UiSelect = "UI_Select";
        public const string CoinCollect = "COIN_Collect";
        public const string PickupWeapon = "PICKUP_Weapon";
        public const string MusExplore = "MUS_Explore";
        public const string MusCombat = "MUS_Combat";
        public const string StgLockdown = "STG_Lockdown";
        public const string StgCleared = "STG_Cleared";
        public const string StgExtraction = "STG_Extraction";
        public const string MusMenu = "MUS_Menu";
        /// <summary>The intro flyover's music: plays once from Play and rings out into the level (VantageMusic).</summary>
        public const string MusIntro = "MUS_Intro";
        // The finale's boss reveal (VantageBossReveal): the cutscene's sound, the machine's roar, the fight's stinger.
        public const string BossReveal = "BOSS_Reveal";
        public const string BossRoar = "BOSS_Roar";
        public const string StgBossFight = "STG_BossFight";
        /// <summary>The boss fight's own track: loops from the end of the reveal until the boss dies (VantageMusic).</summary>
        public const string MusBossFight = "MUS_BossFight";
        /// <summary>The ending's track: from the boss's death through the extraction and the end screen.</summary>
        public const string MusEnd = "MUS_End";
        // Bodies, guns and robots (2026-11-12). GUN_Pistol, GUN_Empty and PLAYER_Jump replace the template's own
        // clips on the player (VantageArsenal); the rest play from our code.
        public const string BodyFall = "BODY_Fall";
        public const string GunPistol = "GUN_Pistol";
        /// <summary>The player's drum rifle, one shot per clip (2026-11-18; cut from the user's DRUMGUN_Fireshot render).</summary>
        public const string GunRifle = "GUN_Rifle";
        public const string GunEmpty = "GUN_Empty";
        public const string PlayerJump = "PLAYER_Jump";
        public const string RobotFire = "ROBOT_Fire";
        public const string RobotHit = "ROBOT_Hit";
        // Drone and turret shots (2026-11-16). Empty: ROBOT_Fire pitched up (drone) or down (turret), see VantageDrone.
        public const string DroneFire = "DRONE_Fire";
        public const string TurretFire = "TURRET_Fire";
        // The helicopter's cannon in the boss fight (2026-11-16). Empty: ROBOT_Fire pitched down, see VantageHelicopterSupport.
        public const string HeliGun = "HELI_Gun";
        /// <summary>A swoosh on a cutscene's camera cut (2026-11-23; VantageAudio.Swoosh: its peak lands on the cut).</summary>
        public const string CamSwoosh = "CAM_Swoosh";
        /// <summary>A cinematic hit on the big cutscene cuts (2026-12-07, cut from the user's Reaktor render): the intro's cut to the deserter's body, the boss reveal's cut to the arc.</summary>
        public const string CamImpact = "CAM_Impact";
        /// <summary>The level 3 heavy robot powering up the first time it sees or is hit by the player (2026-12-07, the user's Reaktor render).</summary>
        public const string RobotWake = "ROBOT_Wake";
        /// <summary>A grenade going off (2026-12-09, the user's take; VantageGrenadeBlast layers a thump, debris and a duck under it).</summary>
        public const string GrenadeExplosion = "GRENADE_Explosion";
        // The guide sounds: one at a time, at the player's next goal (VantageGoalSound).
        public const string GuidePa = "GUIDE_PA";
        public const string GuideStairs = "GUIDE_Stairs";
        public const string GuideRadio = "GUIDE_Radio";
        public const string GuidePhone = "GUIDE_Phone";
        public const string KeySlotBeep = "KEYSLOT_Beep";
        public const string GuideWind = "GUIDE_Wind";
        public const string GuideHeliRadio = "GUIDE_HeliRadio";

        // The player character's voice (2026-11-30, the user's ElevenLabs recordings, mp3): which part plays when is in VantageVoice.
        public const string VoStart = "VO_Guide_Start";
        public const string VoLevel2 = "VO_Guide_Level2";
        public const string VoRifle = "VO_Guide_Rifle";
        public const string VoKey = "VO_Guide_Key";
        public const string VoLevel3 = "VO_Guide_Level3";
        public const string VoGrenades = "VO_Guide_Grenades";
        public const string VoHelipad = "VO_Guide_Helipad";
        public const string VoMech = "VO_Guide_Mech";
        public const string VoEnd = "VO_Guide_End";

        public static readonly string[] All =
        {
            AmbExterior, AmbL1, AmbL2, AmbL3, AmbHelipad, AmbDebris, FsConcrete, FsMetal, FsDirt, AlarmSiren, ShutterSlam,
            ShutterRoll, GateOpen, DoorOpen, KeyPickup, KeySlotTurn, SentryGlint, SentryCrack, SentryWarningCall, VoContact, RobotDeflect,
            RobotServo, RobotTelegraph, DroneHum, HeliRotor, UiMove, UiSelect, CoinCollect, PickupWeapon, MusExplore,
            MusCombat, StgLockdown, StgCleared, StgExtraction, MusMenu, MusIntro, BossReveal, BossRoar, StgBossFight, MusBossFight, MusEnd, BodyFall, GunPistol, GunRifle, GunEmpty, PlayerJump, RobotFire, RobotHit, GuidePa, GuideStairs, GuideRadio, GuidePhone,
            KeySlotBeep, GuideWind, GuideHeliRadio, DroneFire, TurretFire, HeliGun, CamSwoosh, CamImpact, RobotWake, GrenadeExplosion,
            VoStart, VoLevel2, VoRifle, VoKey, VoLevel3, VoGrenades, VoHelipad, VoMech, VoEnd,
        };
    }
}
