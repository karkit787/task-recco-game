using System;
using System.Collections.Generic;
using System.Linq;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    [DisallowMultipleComponent]
    public sealed class GuildRecommendationController : MonoBehaviour
    {
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private RecommendationRankingService _ranking;
        [SerializeField] private RecommendationCandidateService _candidates;

        private readonly HashSet<string> _rejected = new(StringComparer.Ordinal);
        private readonly HashSet<string> _skipped = new(StringComparer.Ordinal);
        private RecommendationRankingResult _result;
        private int _lastActionFrame = -1;
        public RankedRecommendation Current { get; private set; }
        public string Message { get; private set; }
        public bool NeedsSharing { get; private set; }
        public bool HasNext => Current != null && _result.Ranked.Any(r =>
            r.InstanceId != Current.InstanceId && !Seen(r.InstanceId));
        public event Action Changed;

        private void OnEnable() => _interaction.GuildChanged += OnGuildChanged;

        private void OnDisable()
        {
            _interaction.GuildChanged -= OnGuildChanged;
            Clear();
            _interaction.CloseGuild();
        }

        private void OnGuildChanged()
        {
            if (!_interaction.GuildOpen || _interaction.CurrentGuildPage != PlayerInteraction.GuildPage.Recommendation)
                Clear();
        }

        private void Clear()
        {
            _result = null;
            Current = null;
            NeedsSharing = false;
            Message = null;
            _rejected.Clear();
            _skipped.Clear();
            Changed?.Invoke();
        }

        public void Request()
        {
            if (!isActiveAndEnabled || !_interaction.GuildInteractionValid() ||
                _interaction.CurrentGuildPage != PlayerInteraction.GuildPage.Menu) return;
            Clear();
            var perception = _interaction.GetComponent<PlayerPerception>();
            var history = _interaction.ActiveGuild.Knowledge.ContributionHistory;
            var snapshot = history.LastOrDefault(c => c.SourceId == perception.KnowledgeSourceId &&
                float.IsFinite(c.PlayerLocation.x) && float.IsFinite(c.PlayerLocation.y));
            _interaction.ShowGuildPage(PlayerInteraction.GuildPage.Recommendation);
            if (snapshot == null)
            {
                NeedsSharing = true;
                Message = "Location-personalized recommendations require sharing. You can choose to share or continue exploring.";
                Changed?.Invoke();
                return;
            }

            try
            {
                _result = _ranking.Rank(Player, RecommendationRankingContext.FromAuthorizedSnapshot(snapshot));
                Advance();
            }
            catch (InvalidOperationException)
            {
                Message = "Recommendations are currently unavailable. Please try again later.";
                Changed?.Invoke();
            }
        }

        private PlayerActiveObjectives Player => _interaction.GetComponent<PlayerActiveObjectives>();
        private bool Seen(string id) => _rejected.Contains(id) || _skipped.Contains(id);

        private bool CanAct()
        {
            if (!isActiveAndEnabled || !_interaction.GuildOpen ||
                _interaction.CurrentGuildPage != PlayerInteraction.GuildPage.Recommendation || Current == null ||
                _lastActionFrame == Time.frameCount) return false;
            if (!_interaction.GuildInteractionValid()) { _interaction.CloseGuild(); return false; }
            _lastActionFrame = Time.frameCount;
            return true;
        }

        public void Reject()
        {
            if (!CanAct()) return;
            _rejected.Add(Current.InstanceId);
            Advance();
        }

        public void Next()
        {
            if (!CanAct()) return;
            _skipped.Add(Current.InstanceId);
            Advance();
        }

        public void Accept()
        {
            if (!CanAct()) return;
            var record = Current.Objective;
            var objective = WorldObjective.ResolveActiveById(Player.gameObject.scene, record.InstanceId);
            try
            {
                if (_result.Ranked.Contains(Current) && IsCurrent(record) && Player.TryAccept(objective))
                {
                    _interaction.CloseGuild();
                    return;
                }
            }
            catch (InvalidOperationException)
            {
                _interaction.NotifyGuild("Recommendations are currently unavailable.");
                _interaction.CloseGuild();
                return;
            }

            _skipped.Add(record.InstanceId);
            _interaction.NotifyGuild("That recommendation is no longer available or eligible.");
            Advance();
        }

        private bool IsCurrent(ObjectiveKnowledgeRecord record) =>
            _candidates.GetCandidates(Player).Candidates.Contains(record);

        private void Advance()
        {
            Current = null;
            Message = null;
            try
            {
                var eligible = _candidates.GetCandidates(Player).Candidates;
                if (_result.Ranked.Any(r => !Seen(r.InstanceId) && !eligible.Contains(r.Objective)) ||
                    eligible.Any(r => !_result.Ranked.Any(entry => entry.Objective == r)))
                {
                    _interaction.NotifyGuild("Available recommendations changed. The Guild refreshed its suggestions.");
                    _result = _ranking.Rank(Player, _result.Context);
                }
                Current = _result.Ranked.FirstOrDefault(r => !Seen(r.InstanceId));
                if (Current == null)
                    Message = _rejected.Count + _skipped.Count == 0
                        ? "No suitable recommendations available right now. Continue exploring or share information about nearby objectives."
                        : "No more suitable recommendations in this session.";
            }
            catch (InvalidOperationException)
            {
                Message = "Recommendations are currently unavailable. Please try again later.";
            }
            Changed?.Invoke();
        }
    }
}
