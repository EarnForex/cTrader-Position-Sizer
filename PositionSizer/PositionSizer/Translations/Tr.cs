using System.Collections.Generic;
using System.Reflection;

namespace cAlgo.Robots;

/// <summary>
/// The texts of the panel, chart labels, message boxes, and log in the language of the Language input.
/// English.cs declares them all; every other file of this folder replaces those it has a translation for.
/// The names are those of MT5's translation files without the TRANSLATION_ prefix.
/// CT_ marks a text that only the cTrader version has; CT_LOG_ marks a line of the log.
/// The texts of the input parameters are in the Inputs... classes, see the top of PositionSizer.cs.
/// </summary>
public static partial class Tr
{
    // The English texts, kept so that another language can be loaded later in the same process.
    private static Dictionary<FieldInfo, string> _english;

    /// <summary>The loaded language.</summary>
    public static InterfaceLanguage Language { get; private set; } = InterfaceLanguage.English;

    /// <summary>Loads the texts of a language; called once at the start, before anything is shown or logged.</summary>
    public static void Load(InterfaceLanguage language)
    {
        if (_english == null)
        {
            _english = new Dictionary<FieldInfo, string>();

            foreach (var field in typeof(Tr).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType == typeof(string))
                    _english[field] = (string)field.GetValue(null);
            }
        }
        else
        {
            foreach (var pair in _english)
                pair.Key.SetValue(null, pair.Value);
        }

        switch (language)
        {
            case InterfaceLanguage.Arabic:
                LoadArabic();
                break;
            case InterfaceLanguage.ChineseSimplified:
                LoadChineseSimplified();
                break;
            case InterfaceLanguage.ChineseTraditional:
                LoadChineseTraditional();
                break;
            case InterfaceLanguage.Japanese:
                LoadJapanese();
                break;
            case InterfaceLanguage.Portuguese:
                LoadPortuguese();
                break;
            case InterfaceLanguage.Russian:
                LoadRussian();
                break;
            case InterfaceLanguage.Spanish:
                LoadSpanish();
                break;
            case InterfaceLanguage.Ukrainian:
                LoadUkrainian();
                break;
        }

        Language = language;
    }
}