using UnityEngine;

public class LenguageObject : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite ru_sprite;
    [SerializeField] private Sprite en_sprite;

    private LanguageManager.Language current_leng;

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
        current_leng = lang;
        ToogleImage();
    }

    private void ToogleImage()
    {
        switch (current_leng)
        {
            case LanguageManager.Language.En:
                sprite.sprite = en_sprite;
                break;
            case LanguageManager.Language.Ru:
                sprite.sprite = ru_sprite;
                break;
        }
    }
}
