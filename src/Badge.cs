using AfterHours.Core;
using Godot;
using System;
using System.IO;
using System.Linq;

namespace AfterHours;

public partial class Main
{
    private void SignBadge(bool oldSlot, Action<string> signed, Action cancel)
    {
        Screen(Page.Signature,cancel);
        Picture("art/"+_book.Nodes[_book.Start].Bg);
        Box(0,0,Width,Height,new("041322aa"));
        var paper=new Color("fff5dc");
        var ink=new Color("142c37");
        // Keep the field and both controls in one row above the landscape keyboard.
        if (IsMobileLayout)
        {
            Box(88,24,1424,307,paper,Gold,24);
            Box(89,25,1422,78,ink,default,22);
            Box(89,70,1422,33,ink);
            Text(T("badgeHeader"),134,29,1332,70,31,Mint,true,bold:true);
            Text(T("badgeField"),123,128,105,91,30,ink,true);
            Text(oldSlot ? T("badgeLegacy") : F("badgeGuide", Session.NameLimit),
                140,239,1320,73,26,ink,true,wrap:true);
        }
        else
        {
            // The tag hangs from two strands on the door.
            Box(753,-10,6,239,new("d3934f"),default,2);
            Box(841,-10,6,239,new("f3c780"),default,2);
            Box(377,168,858,610,new("02091499"),default,29);
            Box(368,151,864,608,paper,Gold,26);
            Box(369,152,862,124,ink,default,24);
            Box(369,234,862,44,ink);
            Box(717,177,166,25,new("04121e"),new("42616a"),12);
            Box(744,178,24,17,new("dfac69"),default,8);
            Box(832,178,24,17,new("dfac69"),default,8);
            Text(T("badgeHeader"),420,205,760,62,29,Mint,true,bold:true);
            Text(T("badgeField"),452,301,695,52,23,ink,true);
            Text(oldSlot ? T("badgeLegacy") : F("badgeGuide",Session.NameLimit),
                433,474,734,89,22,ink,true,wrap:true);
        }
        var input=Put(new LineEdit {
            Name="BadgeName", PlaceholderText=T("badgeHint"),
            Alignment=HorizontalAlignment.Center, KeepEditingOnTextSubmit=true,
            CaretBlink=true
        },IsMobileLayout?246:468,IsMobileLayout?128:364,664,92);
        input.MouseFilter=MouseFilterEnum.Stop;
        input.AddThemeFontSizeOverride("font_size",36);
        input.AddThemeColorOverride("font_color",ink);
        input.AddThemeColorOverride("font_placeholder_color",new Color("798487"));
        input.AddThemeColorOverride("caret_color",ink);
        input.AddThemeStyleboxOverride("normal",Style(new("fffcf4"),new("c6ba9c"),6));
        input.AddThemeStyleboxOverride("focus",Style(Colors.Transparent,new("24806f"),6));
        var filter = new BadgeText();
        bool syncPending = false;
        void SyncKeyboard()
        {
            syncPending = false;
            if (!IsInstanceValid(input) || !input.IsVisibleInTree() || !input.HasFocus() ||
                !input.IsEditing() || input.HasImeText()) return;
            int cursor = input.Text.EnumerateRunes().Take(input.CaretColumn).Sum(r => r.Utf16SequenceLength);
            DisplayServer.VirtualKeyboardShow(input.Text, cursorStart: cursor);
        }
        input.TextChanged += value => {
            var (text, caret) = filter.Edit(value, input.CaretColumn);
            if (text == value) return;
            input.Text = text;
            input.CaretColumn = caret;
            // Android mirrors the field in a native EditText. Replace its buffer
            // once per batch so Backspace cannot delete a rejected emoji again.
            if (OS.HasFeature("android") && !syncPending)
            {
                syncPending = true;
                Callable.From(SyncKeyboard).CallDeferred();
            }
        };
        void Submit(string value)
        {
            if (_page!=Page.Signature || input.HasImeText()) return;
            if(!Session.ValidName(value))
            {
                Message(T("badgeInvalid"));
                input.GrabFocus();
                return;
            }
            if (IsMobileLayout) DisplayServer.VirtualKeyboardHide();
            signed(value);
        }
        if (IsMobileLayout)
        {
            _escape = () => { DisplayServer.VirtualKeyboardHide(); cancel(); };
            Btn(T("badgeSign"),1180,128,288,92,()=>Submit(input.Text),true,31);
            Btn(T("badgeBack"),938,128,213,92,_escape,size:28);
        }
        else
        {
            Btn(T("badgeSign"),716,600,412,81,()=>Submit(input.Text),true,27);
            Btn(T("badgeBack"),472,600,222,81,cancel,size:22);
        }
        input.TextSubmitted+=Submit;
        input.GrabFocus();
        input.Edit();
    }

    private void SmokeSignature()
    {
        void Check(bool ok)
        {
            if(!ok) throw new InvalidDataException(nameof(SignBadge));
        }
        void Sign(string name)
        {
            Check(_page==Page.Signature);
            var field=_surface.GetNode<LineEdit>("BadgeName");
            field.Text=name;
            field.EmitSignal(LineEdit.SignalName.TextSubmitted,field.Text);
        }
        StartGame();
        for (int i=0; i<_run.Current.Lines.Length && _page==Page.Game; i++)
        {
            _speech.VisibleCharacters=-1;
            Advance();
        }
        var input = _surface.GetNode<LineEdit>("BadgeName");
        input.Text = "lu na\U0001F600\u200Bstarlit!";
        input.CaretColumn = 7;
        input.EmitSignal(LineEdit.SignalName.TextChanged, input.Text);
        Check(input.Text == "lunastarlit!" && input.CaretColumn == 4);
        Sign("A\U0001F600");
        Check(_page==Page.Signature && !_saves.Exists(Saves.Key(0)));
        Sign("  ");
        Check(_page==Page.Signature && !_saves.Exists(Saves.Key(0)));
        Sign("A7");
        Check(_run.Hero=="A7" && _speech.Text.Contains("A7") &&
            _saves.Read<Slot>(Saves.Key(0)).Hero=="A7");
        var legacy=_run.Snapshot() with { Hero=null };
        Check(_saves.Write(Saves.Key(1),legacy));
        Load(1);
        _escape();
        Check(_run.Hero=="A7" && _saves.Read<Slot>(Saves.Key(1)).Hero==null);
        Load(1);
        Sign("B9");
        Check(_run.Hero=="B9" && _run.At==legacy.Current && _saves.Read<Slot>(Saves.Key(1)).Hero=="B9");
        History();
        Check(_surface.GetChildren().OfType<Label>().Any(l=>l.Text.Contains("B9")));
        Return();
        Save(2);
        StartGame();
        Save(0);
        Check(_run.Hero==null && _saves.Read<Slot>(Saves.Key(0)).Hero=="B9");
        Load(2);
        Check(_page==Page.Game && _run.Hero=="B9");
        GD.Print("AFTERHOURS_SIGNATURE_OK");
    }
}
