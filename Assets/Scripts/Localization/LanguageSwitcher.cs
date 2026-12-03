using TMPro;
using UnityEngine;

[AddComponentMenu("Localization/Language Switcher")]
public class LanguageSwitcher : MonoBehaviour
{
    [SerializeField] private LanguageManager.Language currentLanguage = LanguageManager.Language.Ru;
    [SerializeField] private TMP_Text buttonLabel;

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            LanguageManager.CurrentLanguage = currentLanguage;
        }
    }

    private void Awake()
    {
        LanguageManager.CurrentLanguage = currentLanguage;
    }

    private void OnEnable()
    {
        LanguageManager.OnLanguageChanged += HandleLanguageChanged;
        HandleLanguageChanged(LanguageManager.CurrentLanguage);
    }

    private void OnDisable()
    {
        LanguageManager.OnLanguageChanged -= HandleLanguageChanged;
    }

    private void HandleLanguageChanged(LanguageManager.Language lang)
    {
        currentLanguage = lang;

        if (buttonLabel != null)
        {
            buttonLabel.text = lang == LanguageManager.Language.Ru ? "RU" : "EN";
        }
    }

    [ContextMenu("Toggle Language")]
    public void ToggleLanguage()
    {
        currentLanguage = currentLanguage == LanguageManager.Language.Ru
            ? LanguageManager.Language.En
            : LanguageManager.Language.Ru;
        LanguageManager.CurrentLanguage = currentLanguage;
        Debug.Log($"Language switched to: {currentLanguage}");
    }

    [ContextMenu("Set Russian")]
    public void SetRussian() => SetLanguage(LanguageManager.Language.Ru);

    [ContextMenu("Set English")]
    public void SetEnglish() => SetLanguage(LanguageManager.Language.En);

    private void SetLanguage(LanguageManager.Language lang)
    {
        currentLanguage = lang;
        LanguageManager.CurrentLanguage = lang;
    }
}