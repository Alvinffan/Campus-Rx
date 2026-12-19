using System;
using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>Everything written to the save file (JsonUtility). Add fields at the end and bump <see cref="CurrentVersion"/>.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 5;

        public int version;
        public GameTime time;
        public PlayerStats stats;
        public List<AttendanceRecord> attended = new List<AttendanceRecord>();

        [Header("Where the player wakes up")]
        public bool hasWakePoint;
        public string wakePlaceId;
        public Vector3 wakePosition;
        public float wakeYaw;

        [Header("Phone chats (v2)")]
        public List<SavedPhoneMessage> phoneMessages = new List<SavedPhoneMessage>();

        [Header("Player outfit (v3)")]
        [Tooltip("New-game choice: \"m\" or \"f\" (empty in old saves = boy).")]
        public string playerGender = "";
        public bool hasPlayerLook;
        public CampusRx.Characters.CharacterAppearance playerLook;

        [Header("Side quests (v4)")]
        public List<CampusRx.Quests.QuestProgress> quests = new List<CampusRx.Quests.QuestProgress>();

        [Header("Flags (v5): small yes/no facts such as club.band.joined")]
        public List<string> flags = new List<string>();

        [Header("Dorm chores (v5)")]
        public bool hasChores;
        public int choresNextRoundDay;
        public int choresRoundDay = -1;
        public List<int> choresTrash = new List<int>();

        // Canteens (no version bump: missing = empty). "canteen_2=7" = meals eaten there.
        public List<string> canteenMeals = new List<string>();
    }

    /// <summary>A chat message as stored in the save (replies can't be stored, so open questions come back expired).</summary>
    [Serializable]
    public sealed class SavedPhoneMessage
    {
        public string threadId;
        public string senderKey;
        public string textKey;
        public string[] args;
        public GameTime time;
        public bool expired;
    }
}
