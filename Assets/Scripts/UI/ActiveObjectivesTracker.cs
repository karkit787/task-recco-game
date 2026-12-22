using System.Collections.Generic;
using TaskReccoGame.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TaskReccoGame.UI
{
    public sealed class ActiveObjectivesTracker : MonoBehaviour
    {
        [SerializeField] private PlayerActiveObjectives _activeObjectives;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _heading;
        [SerializeField] private RectTransform _content;
        [SerializeField] private LayoutElement _viewportLayout;
        [SerializeField] private ActiveObjectiveEntry _template;
        [SerializeField, Min(1f)] private float _maxListHeight = 470f;

        private readonly List<ActiveObjectiveEntry> _entries = new();

        private void OnEnable()
        {
            _activeObjectives.Changed += RefreshEntries;
            RefreshEntries();
        }

        private void OnDisable() => _activeObjectives.Changed -= RefreshEntries;

        private void RefreshEntries()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                if (!_activeObjectives.IsAccepted(entry.Objective.InstanceId))
                {
                    _entries.RemoveAt(i);
                    entry.gameObject.SetActive(false);
                    Destroy(entry.gameObject);
                }
            }

            var objectives = _activeObjectives.Objectives;
            for (int i = _entries.Count; i < objectives.Count; i++)
            {
                var entry = Instantiate(_template, _content);
                entry.name = objectives[i].InstanceId;
                entry.Bind(objectives[i]);
                entry.gameObject.SetActive(true);
                _entries.Add(entry);
            }

            _panel.SetActive(_entries.Count > 0);
            if (_entries.Count > 0)
            {
                _heading.SetText("ACTIVE OBJECTIVES ({0})", _entries.Count);
                LateUpdate();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_panel.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
                _viewportLayout.preferredHeight = Mathf.Min(_maxListHeight, LayoutUtility.GetPreferredHeight(_content));
            }
        }

        private void LateUpdate()
        {
            Vector2 position = _activeObjectives.transform.position;
            foreach (var entry in _entries)
            {
                entry.Refresh(position);
            }
        }
    }
}
