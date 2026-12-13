using System;
using GameMarketSim.Core;
using GameMarketSim.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameMarketSim.UI
{
    public enum ConfirmModalTone
    {
        Office = 0,
        Warning = 1,
        Evening = 2
    }

    public readonly struct ConfirmModalRequest
    {
        public readonly string CategoryTag;
        public readonly string Title;
        public readonly string CostLabel;
        public readonly string Description;
        public readonly ConfirmModalTone Tone;
        public readonly Action OnConfirmed;
        public readonly Action OnCancelled;

        public ConfirmModalRequest(
            string categoryTag,
            string title,
            string costLabel,
            string description,
            ConfirmModalTone tone,
            Action onConfirmed,
            Action onCancelled = null)
        {
            CategoryTag = string.IsNullOrWhiteSpace(categoryTag) ? "POTWIERDZENIE DECYZJI" : categoryTag;
            Title = title ?? string.Empty;
            CostLabel = string.IsNullOrWhiteSpace(costLabel) ? "Bezpłatnie" : costLabel;
            Description = description ?? string.Empty;
            Tone = tone;
            OnConfirmed = onConfirmed;
            OnCancelled = onCancelled;
        }
    }

    /// <summary>
    /// Reusable UI Toolkit confirmation modal presenter (<c>ConfirmModal.uxml</c>) used by both
    /// <see cref="OfficeMonitorPresenter"/> and <see cref="ApartmentPresenter"/> to preview costs and
    /// atmospheric Polish consequences before executing an action.
    /// </summary>
    public sealed class ConfirmModalPresenter : MonoBehaviour
    {
        private const string HiddenClassName = "hidden";

        [SerializeField] private UIDocument uiDocument;

        private EventBus _eventBus;
        private GameStateMachine _stateMachine;

        private VisualElement _documentRoot;
        private VisualElement _backdrop;
        private VisualElement _modalBox;
        private Label _categoryBadge;
        private Label _titleLabel;
        private Label _costValueLabel;
        private Label _descriptionLabel;
        private Button _acceptButton;
        private Button _cancelButton;

        private Action _onConfirmed;
        private Action _onCancelled;
        private bool _isOpen;
        private bool _isBound;
        private bool _pendingBind;

        public bool IsOpen => _isOpen;
        public int LastClosedOnEscapeFrame { get; private set; } = -1;

        public void Initialize(EventBus eventBus, GameStateMachine stateMachine = null)
        {
            Unbind();
            _eventBus = eventBus;
            _stateMachine = stateMachine;
            _pendingBind = true;
            Bind();
        }

        private void OnEnable()
        {
            if (_eventBus != null)
            {
                _pendingBind = true;
                Bind();
            }
        }

        private void Update()
        {
            if (_pendingBind && !_isBound)
            {
                Bind();
            }

            if (_isOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                LastClosedOnEscapeFrame = Time.frameCount;
                HandleCancelClicked();
            }
        }

        private void OnDisable()
        {
            Unbind();
        }

        public void Show(ConfirmModalRequest request)
        {
            if (!_isBound)
            {
                Bind();
            }

            if (!_isBound || _backdrop == null || _modalBox == null)
            {
                // Safe fallback if the modal UXML is not yet wired in the scene: execute directly rather than locking out actions.
                request.OnConfirmed?.Invoke();
                return;
            }

            _onConfirmed = request.OnConfirmed;
            _onCancelled = request.OnCancelled;

            if (_categoryBadge != null)
            {
                _categoryBadge.text = request.CategoryTag;
            }

            if (_titleLabel != null)
            {
                _titleLabel.text = request.Title;
            }

            if (_costValueLabel != null)
            {
                _costValueLabel.text = request.CostLabel;
            }

            if (_descriptionLabel != null)
            {
                _descriptionLabel.text = request.Description;
            }

            if (_acceptButton != null)
            {
                _acceptButton.text = "Potwierdź";
            }

            if (_cancelButton != null)
            {
                _cancelButton.text = "Anuluj";
            }

            _modalBox.RemoveFromClassList("confirm-tone-office");
            _modalBox.RemoveFromClassList("confirm-tone-warning");
            _modalBox.RemoveFromClassList("confirm-tone-evening");

            switch (request.Tone)
            {
                case ConfirmModalTone.Warning:
                    _modalBox.AddToClassList("confirm-tone-warning");
                    break;
                case ConfirmModalTone.Evening:
                    _modalBox.AddToClassList("confirm-tone-evening");
                    break;
                default:
                    _modalBox.AddToClassList("confirm-tone-office");
                    break;
            }

            _isOpen = true;
            SetVisible(true);
        }

        public void Hide()
        {
            _isOpen = false;
            _onConfirmed = null;
            _onCancelled = null;
            SetVisible(false);
        }

        private void Bind()
        {
            if (_isBound || !isActiveAndEnabled || uiDocument == null || _eventBus == null)
            {
                return;
            }

            VisualElement root = uiDocument.rootVisualElement;
            if (root == null)
            {
                _pendingBind = true;
                return;
            }

            _pendingBind = false;
            _documentRoot = root;

            _documentRoot.pickingMode = PickingMode.Ignore;
            _documentRoot.style.position = Position.Absolute;
            _documentRoot.style.left = 0f;
            _documentRoot.style.top = 0f;
            _documentRoot.style.right = 0f;
            _documentRoot.style.bottom = 0f;

            _backdrop = root.Q<VisualElement>("confirm-modal-backdrop");
            _modalBox = root.Q<VisualElement>("confirm-modal-box");
            _categoryBadge = root.Q<Label>("confirm-category-badge");
            _titleLabel = root.Q<Label>("confirm-title-label");
            _costValueLabel = root.Q<Label>("confirm-cost-value-label");
            _descriptionLabel = root.Q<Label>("confirm-description-label");
            _acceptButton = root.Q<Button>("confirm-accept-button");
            _cancelButton = root.Q<Button>("confirm-cancel-button");

            if (_backdrop == null || _modalBox == null || _acceptButton == null || _cancelButton == null)
            {
                Debug.LogError("[ConfirmModalPresenter] Required elements missing in ConfirmModal.uxml.", this);
                return;
            }

            _acceptButton.clicked += HandleAcceptClicked;
            _cancelButton.clicked += HandleCancelClicked;
            _backdrop.RegisterCallback<PointerDownEvent>(HandleBackdropPointerDown);

            _eventBus.Subscribe<PhaseChangedEvent>(HandlePhaseChanged);
            _eventBus.Subscribe<SessionRestartedEvent>(HandleSessionRestarted);

            _isBound = true;
            Hide();
        }

        private void Unbind()
        {
            _pendingBind = false;
            if (!_isBound)
            {
                return;
            }

            if (_acceptButton != null)
            {
                _acceptButton.clicked -= HandleAcceptClicked;
            }

            if (_cancelButton != null)
            {
                _cancelButton.clicked -= HandleCancelClicked;
            }

            if (_backdrop != null)
            {
                _backdrop.UnregisterCallback<PointerDownEvent>(HandleBackdropPointerDown);
            }

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<PhaseChangedEvent>(HandlePhaseChanged);
                _eventBus.Unsubscribe<SessionRestartedEvent>(HandleSessionRestarted);
            }

            _isOpen = false;
            _onConfirmed = null;
            _onCancelled = null;
            _documentRoot = null;
            _backdrop = null;
            _modalBox = null;
            _isBound = false;
        }

        private void HandleAcceptClicked()
        {
            Action callback = _onConfirmed;
            Hide();
            callback?.Invoke();
        }

        private void HandleCancelClicked()
        {
            Action callback = _onCancelled;
            Hide();
            callback?.Invoke();
        }

        private void HandleBackdropPointerDown(PointerDownEvent evt)
        {
            if (!_isOpen || evt.button != 0)
            {
                return;
            }

            if (evt.target == _backdrop)
            {
                HandleCancelClicked();
                evt.StopPropagation();
            }
        }

        private void HandlePhaseChanged(PhaseChangedEvent evt)
        {
            if (_isOpen)
            {
                Hide();
            }
        }

        private void HandleSessionRestarted(SessionRestartedEvent evt)
        {
            if (_isOpen)
            {
                Hide();
            }
        }

        private void SetVisible(bool visible)
        {
            DisplayStyle targetDisplay = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_documentRoot != null)
            {
                _documentRoot.style.display = targetDisplay;
            }

            if (_backdrop != null)
            {
                _backdrop.EnableInClassList(HiddenClassName, !visible);
                _backdrop.style.display = targetDisplay;
                _backdrop.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
            }
        }
    }
}
