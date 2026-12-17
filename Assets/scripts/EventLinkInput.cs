using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal static class EventLinkInput
{
    internal static void BindDraft(InputField[] fields, Toggle[] icons, GameObject[] indicators)
    {
        if (fields == null || fields.Length == 0 || fields[0] == null || icons == null) return;
        foreach (var field in fields)
            if (field != null) field.gameObject.SetActive(false);
        for (int i = 0; i < icons.Length; i++)
        {
            var icon = icons[i];
            if (icon == null) continue;
            icon.SetIsOnWithoutNotify(false);

            if (i >= fields.Length || fields[i] == null) continue;
            var field = fields[i];
            var indicator = indicators != null && i < indicators.Length ? indicators[i] : null;
            var hold = icon.gameObject.AddComponent<EventPacketSlotHold>();
            hold.BindLinkDelete((RectTransform)icon.transform,
                () => icon.isActiveAndEnabled && icon.IsInteractable() && !string.IsNullOrWhiteSpace(field.text),
                () => Commit(icon, field, indicator, string.Empty));
        }

        var section = fields[0].transform.parent?.parent;
        if (section == null) return;
        foreach (Transform child in section)
            if (child.TryGetComponent<Text>(out var caption) && caption.text.Trim() == "URL")
                child.gameObject.SetActive(false);
    }

    internal static void ClearDraft(InputField[] fields, GameObject[] indicators)
    {
        if (fields != null)
            foreach (var field in fields)
                if (field != null) field.SetTextWithoutNotify(string.Empty);
        if (indicators != null)
            foreach (var indicator in indicators)
                if (indicator != null) indicator.SetActive(false);
    }

    internal static void Open(MonoBehaviour host, Toggle icon, InputField field, GameObject indicator, string label)
    {
        if (icon == null || !icon.isOn) return;
        icon.SetIsOnWithoutNotify(false);
        if (field == null || !icon.isActiveAndEnabled) return;
        icon.GetComponent<EventPacketSlotHold>()?.HideDelete();
        if (!string.IsNullOrWhiteSpace(field.text))
        {
            if (TryNormalize(field.text, out string url))
                Application.OpenURL(url);
            else
                eventgetter.instance?.ShowMessagePopup("Check the link", "This link is not a valid website URL.", false);
            return;
        }

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
#if UNITY_EDITOR
        EventLinkEditorWindow.Open(label, field.text, value => Commit(icon, field, indicator, value));
#else
        if (TouchScreenKeyboard.isSupported)
            host.StartCoroutine(EditOnDevice(icon, field, indicator, label));
#endif
    }

#if !UNITY_EDITOR
    private static TouchScreenKeyboard activeKeyboard;
    private static Toggle activeIcon;

    private static IEnumerator EditOnDevice(Toggle icon, InputField field, GameObject indicator, string label)
    {
        yield return null;
        if (icon == null || !icon.isActiveAndEnabled) yield break;
        if (activeKeyboard != null && activeIcon != null && activeIcon.isActiveAndEnabled)
            yield break;
        if (activeKeyboard != null) activeKeyboard.active = false;

        // Other form fields can hide the native text box; URLs must be editable in it.
        bool hideInput = TouchScreenKeyboard.hideInput;
        TouchScreenKeyboard.hideInput = false;
        var keyboard = TouchScreenKeyboard.Open(field.text, TouchScreenKeyboardType.URL,
            false, false, false, false, "Enter URL for " + label, 0);
        activeKeyboard = keyboard;
        activeIcon = icon;
        if (keyboard == null)
        {
            activeIcon = null;
            TouchScreenKeyboard.hideInput = hideInput;
            yield break;
        }
        try
        {
            yield return null;
            while (icon != null && icon.isActiveAndEnabled && keyboard.status == TouchScreenKeyboard.Status.Visible)
                yield return null;
            if (keyboard.status == TouchScreenKeyboard.Status.Done)
                Commit(icon, field, indicator, keyboard.text);
        }
        finally
        {
            keyboard.active = false;
            if (activeKeyboard == keyboard)
            {
                activeKeyboard = null;
                activeIcon = null;
                TouchScreenKeyboard.hideInput = hideInput;
            }
        }
    }
#endif

    private static void Commit(Toggle icon, InputField field, GameObject indicator, string value)
    {
        if (icon == null || !icon.isActiveAndEnabled || field == null) return;
        if (!TryNormalize(value, out string url))
        {
            eventgetter.instance?.ShowMessagePopup("Check the link", "Enter a valid website URL, then try again.", false);
            return;
        }
        field.SetTextWithoutNotify(url);
        if (indicator != null) indicator.SetActive(url.Length != 0);
    }

    internal static bool TryNormalize(string value, out string url)
    {
        url = (value ?? string.Empty).Trim();
        if (url.Length == 0) return true;
        if (url.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\')) return false;
        if (!url.Contains("://")) url = "https://" + url;
        return Uri.TryCreate(url, UriKind.Absolute, out var address) &&
            (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp) &&
            address.HostNameType != UriHostNameType.Unknown && string.IsNullOrEmpty(address.UserInfo);
    }
}

#if UNITY_EDITOR
internal sealed class EventLinkEditorWindow : UnityEditor.EditorWindow
{
    private static EventLinkEditorWindow window;
    private string url;
    private Action<string> apply;

    internal static void Open(string title, string current, Action<string> commit)
    {
        if (window != null) window.Close();
        window = CreateInstance<EventLinkEditorWindow>();
        window.titleContent = new GUIContent("Edit " + title + " Link");
        window.minSize = new Vector2(400, 80);
        window.url = current;
        window.apply = commit;
        window.ShowUtility();
    }

    private void OnGUI()
    {
        url = UnityEditor.EditorGUILayout.TextField("URL", url);
        using (new UnityEditor.EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel")) Close();
            if (GUILayout.Button("Done"))
            {
                apply(url);
                Close();
            }
        }
    }
}
#endif
