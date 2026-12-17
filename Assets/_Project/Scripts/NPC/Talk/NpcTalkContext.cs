namespace CampusRx.NPC
{
    /// <summary>What a student talks about when the player chats with them (picked by <see cref="NpcTalk"/>).</summary>
    public enum NpcTalkContext
    {
        /// <summary>Generic hello; also the fallback when a context has no lines.</summary>
        Greeting,
        /// <summary>Second or later chat with the same NPC today.</summary>
        Repeat,
        /// <summary>Daily chat limit reached: no reward.</summary>
        LimitReached,
        GoingToClass,
        InClass,
        Eating,
        Lake,
        GoingHome,
        Studying,
        HangingOut,
        EarlyMorning,
        LateNight,
        /// <summary>Lazy routine, and the NPC is skipping the class its routine would attend now.</summary>
        LazySkipping,
        /// <summary>The player's energy is low.</summary>
        PlayerTired,
    }
}
