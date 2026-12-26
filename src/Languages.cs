using System;
using System.IO;
using System.Linq;
using Godot;
using AfterHours.Core;

namespace AfterHours;

public partial class Main
{
    private LanguagePack _defaultLanguage;
    private LanguagePack _language;

    private void InitializeLanguages()
    {
        var options = LanguagePack.Discover(_root, e => GD.PushWarning(e));
        _defaultLanguage = LanguagePack.Load(_root, options.Single(p => p.Code == LanguagePack.Default));
        _words = _defaultLanguage.Ui;
        var selected = options.Find(p => p.Code == _profile.Language);
        if (selected != null && selected.Code != LanguagePack.Default)
        {
            try { ApplyLanguage(selected); return; }
            catch (Exception e) when (LanguagePack.Invalid(e)) { GD.PushWarning(e.Message); }
        }
        ApplyLanguage(_defaultLanguage.Info);
    }

    private void ApplyLanguage(LanguageInfo info)
    {
        // Prepare all three pieces before replacing anything on the active screen.
        var language = info.Code == LanguagePack.Default ? _defaultLanguage :
            LanguagePack.Load(_root, info, _defaultLanguage);
        var book = Book.Open(_root, language);
        Session run = null;
        if (_run != null)
        {
            run = new Session(book, _profile);
            if (!run.Restore(_run.Snapshot()) || run.Past.Count != _run.Past.Count)
                throw new InvalidDataException(nameof(Session));
        }
        bool japanese = info.Code.Split('-')[0] == "ja";
        var font = new SystemFont {
            FontNames = japanese
                ? ["Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "Microsoft YaHei UI"]
                : ["Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "SimHei"]
        };
        if (OS.HasFeature("android")) ConfigureFontFallback(font, japanese ? info : _defaultLanguage.Info);
        Theme.DefaultFont = font;
        _language = language;
        _words = language.Ui;
        _book = book;
        _run = run;
        _profile.Language = info.Code;
        GetWindow().Title = T("title");
    }

    private void SmokeLanguages()
    {
        var saved = _run.Snapshot();
        foreach (string code in new[] { "en", "ja", LanguagePack.Default })
        {
            Settings();
            _surface.GetNode<Button>("ChooseLanguage").EmitSignal(Button.SignalName.Pressed);
            var scroll = _surface.GetNode<ScrollContainer>("LanguageList");
            var choice = scroll.FindChild("Language_" + code, true, false) as Button;
            if (choice == null) throw new InvalidDataException(code);
            choice.EmitSignal(Button.SignalName.Pressed);
            if (_page != Page.Settings || _language.Info.Code != code ||
                _saves.Read<Profile>("profile").Language != code) throw new InvalidDataException(code);
            Return();
            if (_run.At != saved.Current || _run.Hero != saved.Hero || !_run.Past.SequenceEqual(saved.Past)
                || !_speech.Text.Contains(saved.Hero) || _speech.Text != _run.Render(_run.Line[1]))
                throw new InvalidDataException("Language switch changed progress");
        }
        GD.Print("AFTERHOURS_LANGUAGES_OK");
    }

    private void Languages()
    {
        Menu(Page.Languages, T("languageTitle"), Settings);
        Btn(T("languageRescan"), 1050,53,232,64,Languages).Name = "RescanLanguages";
        Box(175,185,1250,638,Glass,Edge,20);
        var scroll = Put(new ScrollContainer
        {
            Name = "LanguageList", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true, ScrollDeadzone = 10
        }, 207,213,1186,582);
        scroll.MouseFilter = MouseFilterEnum.Stop;
        scroll.GuiInput += HandleButtonRightClick;
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(list);
        try
        {
            var packs = LanguagePack.Discover(_root, e => GD.PushWarning(e));
            foreach (var info in packs)
            {
                bool active = info.Code == _language.Info.Code;
                string label = info.Name + "    /    " + info.Code + (active ? "        " + T("languageActive") : "");
                var row = MakeButton(label, () => Select(info), active, FitWidth(label, 1136, 30));
                row.Name = "Language_" + info.Code;
                row.CustomMinimumSize = new(0, 100);
                row.FocusMode = FocusModeEnum.All;
                row.MouseFilter = MouseFilterEnum.Pass;
                list.AddChild(row);
                if (active) row.CallDeferred(Control.MethodName.GrabFocus);
            }
            if (packs.Count == 0) Message(T("languageUnavailable"));
        }
        catch (Exception e) when (LanguagePack.Invalid(e))
        {
            GD.PushWarning(e.Message);
            Message(T("languageUnavailable"));
        }

        void Select(LanguageInfo info)
        {
            try { ApplyLanguage(info); }
            catch (Exception e) when (LanguagePack.Invalid(e))
            {
                GD.PushWarning(e.Message);
                Message(T("languageFailed"));
                return;
            }
            Settings();
            Persist();
        }
    }
}
