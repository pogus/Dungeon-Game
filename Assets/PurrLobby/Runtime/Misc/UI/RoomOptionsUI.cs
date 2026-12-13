using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PurrLobby
{
    /// <summary>
    /// Steam lobby room controls. The ROOM CODE plaque is edited in place by the host (empty = new random code),
    /// the PASSWORD plaque locks the room while it holds text (masked, revealed on hover), and guests in a
    /// locked room get a framed password popup. Short failures show as a toast that fades out.
    /// Scene objects (built by Tools/Reliquary/Lobby/Build Room Panels): LobbyScreen/RoomCode Heading,
    /// LobbyScreen/Code/Code Input, LobbyScreen/Password Heading, LobbyScreen/Password/Password Input.
    /// </summary>
    internal sealed class RoomOptionsUI : MonoBehaviour
    {
        private LobbyManager manager;
        private ViewManager views;
        private Button buttonTemplate;
        private TMP_InputField inputTemplate;
        private Button ready;
        private Sprite plaque;
        private Sprite passwordHeading;

        // ROOM CODE plaque
        private TMP_InputField codeInput;
        private bool codeBusy;

        // PASSWORD plaque
        private GameObject passwordRoot;
        private TMP_InputField passwordInput;
        private Hover passwordHover;
        private bool shownRevealed;

        // Guest password popup
        private RectTransform overlay;
        private TMP_Text message;
        private TMP_InputField dialogInput;
        private Button submit;
        private bool dialogOpen;
        private float notAdmittedSince = -1f;

        // Toast
        private CanvasGroup toast;
        private TMP_Text toastText;
        private Coroutine toastRoutine;
        private GameObject mainScreen;
        private Transform lobbyScreen;
        private string localId;
        private bool kickHandled;

        private static readonly Color Cream = new(1f, 0.937f, 0.788f, 1f);

        internal void Initialize(LobbyManager lobbyManager)
        {
            manager = lobbyManager;
            views = FindAnyObjectByType<ViewManager>();
            var main = FindAnyObjectByType<MainMenuView>();
            var lobby = FindAnyObjectByType<LobbyView>();
            if (main == null || lobby == null || views == null) return;

            buttonTemplate = main.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == "Create");
            inputTemplate = main.GetComponentInChildren<JoinButton>(true)?.Input;
            ready = lobby.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name == "Ready");
            var code = lobby.GetComponentInChildren<CodeButton>(true);
            var canvas = main.GetComponentInParent<Canvas>();
            mainScreen = main.gameObject;
            if (buttonTemplate == null || inputTemplate == null || ready == null || code == null || canvas == null)
            {
                Debug.LogError("Room options could not find the MainMenu UI templates.", this);
                return;
            }

            plaque = code.GetComponent<Image>()?.sprite;
            var screen = code.transform.parent;
            lobbyScreen = screen;
            SetupCode(code, screen);
            SetupPassword(screen);

            BuildDialog(canvas.transform);
            BuildToast(canvas.transform);
            manager.OnRoomJoinFailed.AddListener(ShowToast);
            manager.OnRoomJoined.AddListener(_ => ClearTypedCode());
            manager.OnRoomLeft.AddListener(ClearTypedCode);

            // Rooms start public; a password typed in the lobby makes them private.
            buttonTemplate.onClick = new Button.ButtonClickedEvent();
            buttonTemplate.onClick.AddListener(() =>
            {
                if (manager.RoomCodeProvider.IsJoining) return;
                views.OnRoomCreateClicked();
                manager.CreateRoomWithPassword(null);
            });
        }

        private void ClearTypedCode()
        {
            inputTemplate.SetTextWithoutNotify(string.Empty);
            passwordInput?.SetTextWithoutNotify(string.Empty);
        }

        // ---------------------------------------------------------------- ROOM CODE

        private void SetupCode(CodeButton code, Transform screen)
        {
            codeInput = code.transform.Find("Code Input")?.GetComponent<TMP_InputField>();
            if (codeInput == null)
            {
                Debug.LogError("LobbyScreen/Code/Code Input is missing: run Tools/Reliquary/Lobby/Build Room Panels.", this);
                return;
            }

            // The plaque itself no longer acts as a button; the input inside it does the work.
            var button = code.GetComponent<Button>();
            if (button != null) button.enabled = false;
            foreach (var label in code.GetComponentsInChildren<TMP_Text>(true))
                if (!label.transform.IsChildOf(codeInput.transform)) label.gameObject.SetActive(false);
            screen.Find("RoomCode Heading")?.gameObject.SetActive(true);
            codeInput.gameObject.SetActive(true);

            codeInput.lineType = TMP_InputField.LineType.SingleLine;
            codeInput.characterLimit = 12;
            codeInput.onValidateInput = (_, _, c) => c < 128 && char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
            codeInput.onEndEdit.AddListener(text => _ = ApplyCode(text));
        }

        private async System.Threading.Tasks.Task ApplyCode(string typed)
        {
            var lobby = manager.CurrentLobby;
            if (!CanEditRoom(lobby)) return;

            typed = (typed ?? string.Empty).Trim();
            string next;
            if (typed.Length == 0) next = RoomCode.RandomCode();
            else if (!RoomCode.TryNormalize(typed, out next))
            {
                ShowToast("Room codes are 4-12 letters or digits.");
                codeInput.SetTextWithoutNotify(lobby.GetProperty(RoomCode.EditKey));
                return;
            }

            codeInput.SetTextWithoutNotify(next);
            codeBusy = true;
            try
            {
                string error = await manager.RoomCodeProvider.SetRoomCodeAsync(next);
                if (error != null)
                {
                    ShowToast(error);
                    codeInput.SetTextWithoutNotify(manager.CurrentLobby.GetProperty(RoomCode.EditKey));
                }
            }
            finally { codeBusy = false; }
        }

        // ---------------------------------------------------------------- PASSWORD

        private void SetupPassword(Transform screen)
        {
            passwordRoot = screen.Find("Password")?.gameObject;
            passwordInput = passwordRoot != null ? passwordRoot.GetComponentInChildren<TMP_InputField>(true) : null;
            if (passwordInput == null)
            {
                Debug.LogError("LobbyScreen/Password is missing: run Tools/Reliquary/Lobby/Build Room Panels.", this);
                return;
            }

            passwordHeading = screen.Find("Password Heading")?.GetComponent<Image>()?.sprite;
            screen.Find("Password Heading")?.gameObject.SetActive(true);
            passwordRoot.SetActive(true);
            passwordInput.gameObject.SetActive(true);
            passwordInput.lineType = TMP_InputField.LineType.SingleLine;
            passwordInput.characterLimit = 64;
            passwordInput.asteriskChar = '*';
            passwordInput.contentType = TMP_InputField.ContentType.Password;
            passwordHover = passwordRoot.AddComponent<Hover>();
            passwordInput.onEndEdit.AddListener(ApplyPassword);
        }

        private void ApplyPassword(string typed)
        {
            var lobby = manager.CurrentLobby;
            if (!CanEditRoom(lobby)) return;

            typed ??= string.Empty;
            string before = manager.RoomCodeProvider.HostPassword;
            if (typed == (before ?? string.Empty)) return;

            if (!manager.RoomCodeProvider.TrySetPassword(typed))
            {
                ShowToast("Couldn't change the password.");
                passwordInput.SetTextWithoutNotify(before ?? string.Empty);
                return;
            }

            if (typed.Length == 0) ShowToast("No password: the room is public.");
            else if (before == null) ShowToast("Password set: the room is private.");
            else ShowToast("Password changed.");
        }

        private void UpdatePassword(Lobby lobby, bool isHost)
        {
            if (passwordInput == null) return;

            if (!isHost)
            {
                // Guests only see whether the room is locked, never the password.
                passwordInput.interactable = false;
                passwordInput.readOnly = true;
                SetPasswordMode(true);
                string state = lobby.IsLocked ? "Private room" : "Public room";
                if (passwordInput.text != state) passwordInput.SetTextWithoutNotify(state);
                return;
            }

            passwordInput.interactable = true;
            passwordInput.readOnly = false;
            if (!passwordInput.isFocused)
            {
                string current = manager.RoomCodeProvider.HostPassword ?? string.Empty;
                if (passwordInput.text != current) passwordInput.SetTextWithoutNotify(current);
            }
            SetPasswordMode(passwordHover.Over);
        }

        private void SetPasswordMode(bool revealed)
        {
            if (shownRevealed == revealed && passwordInput.contentType ==
                (revealed ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password)) return;
            shownRevealed = revealed;
            passwordInput.contentType = revealed ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            passwordInput.ForceLabelUpdate();
        }

        // ---------------------------------------------------------------- per frame

        private void Update()
        {
            if (overlay == null) return;

            var lobby = manager.CurrentLobby;
            bool started = lobby.GetProperty("Started") == "True";
            bool isHost = lobby.IsValid && lobby.IsOwner;
            ready.interactable = manager.CanReady;

            if (codeInput != null)
            {
                bool canEdit = CanEditRoom(lobby);
                codeInput.interactable = canEdit;
                codeInput.readOnly = !canEdit;
                if (!codeInput.isFocused && !codeBusy)
                {
                    string current = lobby.GetProperty(RoomCode.EditKey) ?? string.Empty;
                    if (codeInput.text != current) codeInput.SetTextWithoutNotify(current);
                }
            }

            if (lobby.IsValid) UpdatePassword(lobby, isHost);
            UpdateKick(lobby, isHost, started);

            // A guest in a locked room waits at the popup until the host admits them. A member who was already
            // inside when the host set a password gets a ticket pushed within a moment, so give that a second.
            // Admission is the only test: it is what disables Ready, so a guest who can't ready always sees why.
            bool notAdmitted = lobby.IsValid && !isHost && !manager.HasConfirmedRun && !manager.IsLocallyAdmitted;
            if (!notAdmitted) notAdmittedSince = -1f;
            else if (notAdmittedSince < 0f) notAdmittedSince = Time.unscaledTime;
            bool waiting = notAdmitted && (Time.unscaledTime - notAdmittedSince > 1f || manager.RoomCodeProvider.AdmissionPending ||
                manager.RoomCodeProvider.AdmissionStatus != null);

            if (waiting)
            {
                if (!dialogOpen) OpenDialog();
                submit.interactable = !manager.RoomCodeProvider.AdmissionPending && !started;
                dialogInput.interactable = submit.interactable;
                message.text = started ? "The host started the run." :
                    manager.RoomCodeProvider.AdmissionStatus ?? "This room is private. Enter the host's password.";
            }
            else if (dialogOpen)
            {
                CloseDialog();
            }
        }

        private void UpdateKick(Lobby lobby, bool isHost, bool started)
        {
            if (!lobby.IsValid) { kickHandled = false; return; }

            int kickSeconds = kickHandled ? 0 : manager.RoomCodeProvider.KickSecondsLeft;
            if (kickSeconds > 0)
            {
                kickHandled = true;
                CloseDialog();
                manager.LeaveLobby();
                manager.OnRoomJoinFailed.Invoke("The host removed you. You can join again in " + kickSeconds + " s.");
                return;
            }

            localId ??= manager.CurrentProvider?.GetLocalUserIdAsync().Result;
            bool canKick = isHost && !started;
            foreach (var entry in lobbyScreen.GetComponentsInChildren<MemberEntry>())
            {
                string id = entry.MemberId;
                bool show = canKick && !string.IsNullOrEmpty(id) && id != localId;
                entry.SetKick(show, () =>
                {
                    if (!manager.RoomCodeProvider.TryKickMember(id))
                        ShowToast("Couldn't remove that player.");
                }, plaque);
            }
        }

        private bool CanEditRoom(Lobby lobby) =>
            lobby.IsValid && lobby.IsOwner && lobby.GetProperty("Started") != "True" && manager.RoomCodeProvider != null;

        // ---------------------------------------------------------------- guest password popup

        private void BuildDialog(Transform canvas)
        {
            var root = new GameObject("Password Dialog", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(canvas, false);
            overlay = (RectTransform)root.transform;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.02f, 0.78f);

            // Everything sits inside one stone plaque.
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(overlay, false);
            var panelRect = (RectTransform)panel.transform;
            Place(panelRect, Vector2.zero, new Vector2(760f, 430f));
            var panelImage = panel.GetComponent<Image>();
            panelImage.sprite = plaque;
            panelImage.type = plaque != null && plaque.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            panelImage.color = Color.white;

            if (passwordHeading != null)
            {
                var heading = new GameObject("Heading", typeof(RectTransform), typeof(Image));
                heading.transform.SetParent(panelRect, false);
                Place((RectTransform)heading.transform, new Vector2(0f, 140f), new Vector2(420f, 82f));
                var image = heading.GetComponent<Image>();
                image.sprite = passwordHeading;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            else
            {
                MakeText(panelRect, new Vector2(0f, 140f), new Vector2(600f, 70f), 44f).text = "PASSWORD";
            }

            message = MakeText(panelRect, new Vector2(0f, 62f), new Vector2(660f, 60f), 26f);

            dialogInput = Instantiate(inputTemplate, panelRect);
            dialogInput.name = "Password Input";
            Place((RectTransform)dialogInput.transform, new Vector2(0f, -12f), new Vector2(440f, 62f));
            dialogInput.onSubmit = new TMP_InputField.SubmitEvent();
            dialogInput.onEndEdit = new TMP_InputField.SubmitEvent();
            dialogInput.onValueChanged = new TMP_InputField.OnChangeEvent();
            dialogInput.onValidateInput = null;
            dialogInput.lineType = TMP_InputField.LineType.SingleLine;
            dialogInput.contentType = TMP_InputField.ContentType.Password;
            dialogInput.asteriskChar = '*';
            dialogInput.characterLimit = 64;
            if (dialogInput.placeholder is TMP_Text placeholder) placeholder.text = "Password";
            dialogInput.onSubmit.AddListener(_ => { if (submit.interactable) SubmitPassword(); });

            submit = MakeButton(panelRect, "Join", new Vector2(-135f, -118f), new Vector2(250f, 70f), SubmitPassword);
            var cancel = MakeButton(panelRect, "Cancel", new Vector2(135f, -118f), new Vector2(250f, 70f), () =>
            {
                manager.LeaveLobby();
                CloseDialog();
            });
            SetLabel(submit, "Join", 26f);
            SetLabel(cancel, "Cancel", 26f);
            foreach (var control in overlay.GetComponentsInChildren<Selectable>(true))
                control.navigation = new Navigation { mode = Navigation.Mode.None };
            overlay.gameObject.SetActive(false);
        }

        private void OpenDialog()
        {
            dialogOpen = true;
            overlay.SetAsLastSibling();
            if (toast != null) toast.transform.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            dialogInput.SetTextWithoutNotify(string.Empty);
            dialogInput.ActivateInputField();
        }

        private void SubmitPassword()
        {
            manager.RoomCodeProvider.SubmitPassword(dialogInput.text);
            dialogInput.SetTextWithoutNotify(string.Empty);
            dialogInput.ActivateInputField();
        }

        private void CloseDialog()
        {
            dialogOpen = false;
            dialogInput.SetTextWithoutNotify(string.Empty);
            overlay.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- toast

        private void BuildToast(Transform canvas)
        {
            var root = new GameObject("Room Toast", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            root.transform.SetParent(canvas, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 300f);
            rect.sizeDelta = new Vector2(820f, 96f);
            var image = root.GetComponent<Image>();
            image.sprite = plaque;
            image.type = plaque != null && plaque.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            toast = root.GetComponent<CanvasGroup>();
            toast.blocksRaycasts = false;
            toast.interactable = false;
            toast.alpha = 0f;
            var backing = new GameObject("Backing", typeof(RectTransform), typeof(Image));
            backing.transform.SetParent(rect, false);
            var backRect = (RectTransform)backing.transform;
            backRect.anchorMin = Vector2.zero;
            backRect.anchorMax = Vector2.one;
            backRect.offsetMin = new Vector2(14f, 12f);
            backRect.offsetMax = new Vector2(-14f, -12f);
            var backImage = backing.GetComponent<Image>();
            backImage.color = new Color(0.03f, 0.04f, 0.03f, 0.72f);
            backImage.raycastTarget = false;
            toastText = MakeText(rect, Vector2.zero, new Vector2(760f, 80f), 30f);
            root.SetActive(false);
        }

        private void ShowToast(string text)
        {
            if (toast == null || string.IsNullOrEmpty(text)) return;
            toastText.text = text;
            // Main menu: between the title and Create Lobby, clear of the code field. Lobby: above Ready.
            // Views stay active and are hidden through their CanvasGroup, so test interactable, not activeInHierarchy.
            var mainGroup = mainScreen != null ? mainScreen.GetComponent<CanvasGroup>() : null;
            bool onMain = mainGroup != null ? mainGroup.interactable : mainScreen != null && mainScreen.activeInHierarchy;
            ((RectTransform)toast.transform).anchoredPosition = new Vector2(0f, onMain ? 682f : 300f);
            toast.transform.SetAsLastSibling();
            toast.gameObject.SetActive(true);
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            // Gentle fade in, hold, fade out (no flashing).
            for (float t = toast.alpha; t < 1f; t += Time.unscaledDeltaTime / 0.25f) { toast.alpha = t; yield return null; }
            toast.alpha = 1f;
            yield return new WaitForSecondsRealtime(2.6f);
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.5f) { toast.alpha = t; yield return null; }
            toast.alpha = 0f;
            toast.gameObject.SetActive(false);
            toastRoutine = null;
        }

        // ---------------------------------------------------------------- helpers

        private Button MakeButton(Transform parent, string name, Vector2 position, Vector2 size, Action action)
        {
            var button = Instantiate(buttonTemplate, parent);
            button.name = name;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => action());
            Place((RectTransform)button.transform, position, size);
            return button;
        }

        private TMP_Text MakeText(Transform parent, Vector2 position, Vector2 size, float fontSize)
        {
            var label = Instantiate(ready.GetComponentInChildren<TMP_Text>(), parent);
            label.name = "Text";
            Place(label.rectTransform, position, size);
            label.fontSize = fontSize;
            label.enableAutoSizing = false;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Cream;
            label.raycastTarget = false;
            label.text = string.Empty;
            return label;
        }

        private static void SetLabel(Button button, string text, float fontSize)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = text;
            label.enableAutoSizing = false;
            label.fontSize = fontSize;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private sealed class Hover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public bool Over { get; private set; }
            public void OnPointerEnter(PointerEventData eventData) => Over = true;
            public void OnPointerExit(PointerEventData eventData) => Over = false;
            private void OnDisable() => Over = false;
        }
    }
}
