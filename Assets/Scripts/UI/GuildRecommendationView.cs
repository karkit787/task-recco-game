using TaskReccoGame.Player;
using TaskReccoGame.Recommendations;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TaskReccoGame.UI
{
    public sealed class GuildRecommendationView : MonoBehaviour
    {
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private GuildRecommendationController _controller;
        [SerializeField] private GameObject _menu;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _details;
        [SerializeField] private Button _share, _request, _menuClose, _consent, _accept, _reject, _next, _close;

        private void OnEnable()
        {
            _interaction.GuildChanged += Refresh;
            _controller.Changed += Refresh;
            _share.onClick.AddListener(Share);
            _request.onClick.AddListener(_controller.Request);
            _menuClose.onClick.AddListener(CloseMenu);
            _consent.onClick.AddListener(Share);
            _accept.onClick.AddListener(_controller.Accept);
            _reject.onClick.AddListener(_controller.Reject);
            _next.onClick.AddListener(_controller.Next);
            _close.onClick.AddListener(CloseRecommendation);
            Refresh();
        }

        private void OnDisable()
        {
            _interaction.GuildChanged -= Refresh;
            _controller.Changed -= Refresh;
            _share.onClick.RemoveListener(Share);
            _request.onClick.RemoveListener(_controller.Request);
            _menuClose.onClick.RemoveListener(CloseMenu);
            _consent.onClick.RemoveListener(Share);
            _accept.onClick.RemoveListener(_controller.Accept);
            _reject.onClick.RemoveListener(_controller.Reject);
            _next.onClick.RemoveListener(_controller.Next);
            _close.onClick.RemoveListener(CloseRecommendation);
            _interaction.CloseGuild();
            _menu.SetActive(false);
            _panel.SetActive(false);
        }

        private void Share()
        {
            if (_menu.activeSelf || (_panel.activeSelf && _controller.NeedsSharing))
                _interaction.ShowGuildPage(PlayerInteraction.GuildPage.Sharing);
        }

        private void CloseMenu()
        {
            if (_menu.activeSelf) _interaction.CloseGuild();
        }

        private void CloseRecommendation()
        {
            if (_panel.activeSelf) _interaction.CloseGuild();
        }

        private void Refresh()
        {
            _menu.SetActive(_interaction.GuildOpen && _interaction.CurrentGuildPage == PlayerInteraction.GuildPage.Menu);
            _panel.SetActive(_interaction.GuildOpen && _interaction.CurrentGuildPage == PlayerInteraction.GuildPage.Recommendation);
            var current = _controller.Current;
            _accept.gameObject.SetActive(current != null);
            _reject.gameObject.SetActive(current != null);
            _next.gameObject.SetActive(_controller.HasNext);
            _consent.gameObject.SetActive(_controller.NeedsSharing);
            if (current == null)
                _details.text = _controller.Message ?? "";
            else
            {
                var objective = current.Objective;
                _details.text = $"<b>{objective.DisplayName}</b>\n{objective.Type} · {objective.Difficulty}\n" +
                    $"Approx. straight-line distance: {current.Breakdown.Distance:F1} world units\n" +
                    $"From your last shared location\n{objective.CoinReward} Coins + {objective.ScoreReward} Score\n" +
                    $"Meets your capability requirements.\n\n{RecommendationExplanationFormatter.Format(current.Breakdown)}";
            }
            EventSystem.current?.SetSelectedGameObject(null);
        }
    }
}
