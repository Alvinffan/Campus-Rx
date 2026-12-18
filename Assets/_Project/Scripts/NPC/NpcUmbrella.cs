using CampusRx.Core;
using CampusRx.Weather;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>Opens an NPC's umbrella outdoors while it rains (<see cref="WeatherService.RainAmount"/>).</summary>
    public sealed class NpcUmbrella : MonoBehaviour
    {
        const float CheckSeconds = 0.5f;

        GameSession session;
        NpcAgent npc;
        GameObject umbrella;
        float timer;

        public bool IsOpen => umbrella != null && umbrella.activeSelf;

        public void Initialize(GameSession owner, NpcAgent agent, GameObject model)
        {
            session = owner; npc = agent; umbrella = model;
            timer = Random.value * CheckSeconds; // spread the checks over frames
            if (umbrella != null) umbrella.SetActive(false);
        }

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f || umbrella == null) return;
            timer = CheckSeconds;
            bool show = WeatherService.RainAmount > 0.5f && npc != null && !npc.IsHidden && !Indoors();
            if (umbrella.activeSelf != show) umbrella.SetActive(show);
        }

        bool Indoors()
        {
            if (session == null || session.Campus == null) return false;
            var places = session.Campus.Places;
            Vector3 p = transform.position;
            for (int i = 0; i < places.Count; i++)
                if (places[i] != null && places[i].ContainsPoint(p, 0.5f)) return true;
            return false;
        }
    }
}
