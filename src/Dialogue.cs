using System.Collections.Generic;
using Godot;
using System;
using System.Linq;
using AfterHours.Core;
using AfterHours.Arcade;

namespace AfterHours;

public partial class Main
{
    private Label _speech;
    private bool _auto;
    private float _clock;
    private float _skipClock;
    private static readonly int[] Rates = [19,35,65,0];
    private static Color Accent(string key) => key switch
    {
        "gpt" => new("d6c9ff"), "claude" => new("ffb27a"), "gemini" => new("e8abff"),
        "deepseek" => new("90ccff"), "grok" => new("ff9eac"), "hero" => Mint, _ => Gold
    };

    private string Speaker(string key) => key=="hero" && _run.Hero!=null ? _run.Hero : T("who."+key);

    private void DrawScene(Session run, int x=0, int y=0, int w=Width, int h=Height)
    {
        var (background,standing)=run.Current.StageAt(run.At.Line);
        Picture("art/"+background,x,y,w,h);
        if (standing!=null)
        {
            // Keep the complete silhouette inside the viewport, including ears and horns.
            int margin=8*h/Height;
            var figure=Picture("standing/"+standing,x,y+margin,w,h-margin);
            figure.StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered;
        }
    }

    private void ShowLine(bool instant=false)
    {
        Screen(Page.Game);
        _clock=0;
        Episode ep = _run.Current;
        Cue(ep.Bgm);
        string speaker=_run.Line[0];
        Color color=Accent(speaker);
        DrawScene(_run);
        if (IsMobileLayout)
        {
            MobileDialogue(ep, speaker, color);
            if (!instant && Rates[_profile.Speed] != 0) _speech.VisibleCharacters = 0;
            return;
        }
        Box(48,34,472,61,Glass,Edge,9);
        Box(48,48,5,33,Mint);
        Text(_run.Render(ep.Chapter),74,36,425,58,22,Ivory);
        Btn(T("options"),1424,34,128,58,Settings);
        Box(48,599,1504,259,new("071425f4"),Edge,17);
        Text(Speaker(speaker),100,616,560,52,29,color,bold:true);
        Text(F("page",_run.At.Line+1,ep.Lines.Length),1348,619,188,42,18,Dim,true);
        _speech=Text(_run.Render(_run.Line[1]),100,668,1400,96,29,Ivory,wrap:true);
        if(!instant && Rates[_profile.Speed]!=0) _speech.VisibleCharacters=0;
        Btn(T("prev"),100,782,170,53,_run.Past.Count>0 ? Undo : null,size:19);
        Btn(T("manual"),288,782,170,53,_run.Hero==null ? null : ()=>Slots(true),size:19);
        Btn(T("quickload"),476,782,170,53,()=>Slots(false),size:19);
        Btn(T("history"),664,782,170,53,()=>History(),size:19);
        Btn(T("hide"),852,782,170,53,HideHud,size:19);
        Btn(T(_auto?"stop":"auto"),1040,782,170,53,ToggleAuto,size:19);
        Btn(T("next"),1270,782,230,53,Advance,true,22);
    }

    private void MobileDialogue(Episode ep, string speaker, Color color)
    {
        Box(28,24,515,77,Glass,Edge,13);
        Box(28,41,6,43,Mint);
        Text(_run.Render(ep.Chapter),56,25,465,75,28,Ivory);
        Btn(T("options"),1382,24,190,90,Settings,size:30);
        Box(28,544,1544,334,new("071425f4"),Edge,18);
        Text(Speaker(speaker),76,554,840,61,35,color,bold:true);
        Text(F("page",_run.At.Line+1,ep.Lines.Length),1310,557,218,54,25,Dim,true);
        _speech=Text(_run.Render(_run.Line[1]),76,612,1448,130,37,Ivory,wrap:true);
        Btn(T("prev"),53,755,195,98,_run.Past.Count>0 ? Undo : null,size:28);
        Btn(T("save"),261,755,187,98,_run.Hero==null ? null : ()=>Slots(true),size:28);
        Btn(T("load"),461,755,187,98,()=>Slots(false),size:28);
        Btn(T("history"),661,755,187,98,()=>History(),size:28);
        Btn(T("mobileHide"),861,755,148,98,HideHud,size:28);
        Btn(T(_auto?"stop":"auto"),1022,755,200,98,ToggleAuto,size:28);
        Btn(T("next"),1235,755,312,98,Advance,true,32);
    }

    private void ToggleAuto()
    {
        _auto=!_auto;
        ShowLine(true);
    }

    private void HideHud()
    {
        Screen(Page.Screenshot,Return);
        DrawScene(_run);
    }

    private void Undo()
    {
        _auto=false;
        if(_run.Undo()) ShowLine(true);
    }

    public override void _Process(double delta)
    {
        FadeMusic((float)delta);
        if(_page!=Page.Game || _speech==null) return;
        if(Input.IsKeyPressed(Key.Ctrl))
        {
            _skipClock+=(float)delta;
            if(_skipClock>.055f) { _skipClock=0; _speech.VisibleCharacters=-1; Advance(); }
            return;
        }
        _clock+=(float)delta;
        int rate=Rates[_profile.Speed];
        if(_speech.VisibleCharacters>=0)
        {
            int amount=(int)(_clock*rate);
            _speech.VisibleCharacters = amount>=_speech.Text.Length ? -1 : amount;
        }
        if(_auto && _clock>Book.AutoSeconds(_speech.Text,rate)) Advance();
    }

    private void Advance()
    {
        if(_page!=Page.Game) return;
        if(_speech.VisibleCharacters>=0) { _speech.VisibleCharacters=-1; return; }
        if(_run.AwaitingName)
        {
            SignBadge(false, name => {
                if (!_run.Sign(name) || !_run.Step()) throw new InvalidOperationException();
                ShowLine();
                Save(0);
            },Return);
            return;
        }
        if(_run.Step())
        {
            ShowLine();
            if(_run.At.Line==0) Save(0);
            return;
        }
        var ep=_run.Current;
        if(ep.Ending!=null) { Finish(); return; }
        if(ep.Arcade!=null)
        {
            Save(0);
            ChallengePrompt(ep, Scan(), ep.Arcade.Id);
            return;
        }
        Screen(Page.Prompt,Return);
        Picture("art/"+ep.Bg);
        Box(0,0,Width,Height,new("020b1e9f"));
        Text(_run.Render(ep.Chapter),100,132,1400,48,25,Mint,true);
        Text(T("choice"),100,193,1400,78,39,Ivory,true);
        int y=315;
        foreach(var option in _run.Available)
        {
            Btn(_run.Render(option.Text),214,y,1172,82,()=>{
                _run.Choose(option); ShowLine(); Save(0);
            },size:26);
            y+=106;
        }
        Btn(T("prev"),690,789,220,58,Return);
    }

    private void ChallengePrompt(Episode ep, List<Cartridge> carts, string selected)
    {
        Screen(Page.Prompt,Return);
        Picture("art/"+ep.Bg);
        Box(0,0,Width,Height,new("020b1ec9"));
        Text(_run.Render(ep.Chapter),100,132,1400,48,25,Mint,true);
        int i=carts.FindIndex(c=>c.Id==selected);
        var cart=i<0 ? null : carts[i];
        Text(cart?.Title ?? T("missingGame"),100,216,1400,92,52,Ivory,true);
        Text(cart?.Description ?? F("missingHint",selected),100,320,1400,80,27,Dim,true,wrap:true);
        Btn(T("run"),495,441,610,76,cart!=null ? ()=>StartCabinet(cart,true) : null,true);
        if(carts.Count>1 || (i<0 && carts.Count>0))
            Btn(T("switchGame"),495,542,610,66,
                ()=>ChallengePrompt(ep,carts,carts[(i+1)%carts.Count].Id),size:21);
        Btn(T("skip"),495,630,610,66,()=>Settle(null),size:21);
        Btn(T("prev"),690,789,220,58,Return);
    }

    private void Finish()
    {
        _run.Unlock();
        Screen(Page.Ending,Home);
        Persist();
        Save(0);
        var ep=_run.Current;
        Picture("art/"+(ep.Still ?? ep.Bg));
        Box(0,576,Width,324,new("041020df"));
        Text(F("ending",Endings.IndexOf(ep)+1),100,584,1400,56,22,Mint,true);
        Text(_run.Render(ep.Ending.Title),80,643,1440,80,48,Ivory,true,bold:true);
        Btn(T("replay"),474,754,308,70,()=>ViewArt(ep,Finish));
        Btn(T("home"),818,754,308,70,Home,true);
    }

    private void ViewArt(Episode ep, Action back)
    {
        Cue(ep.Bgm);
        Screen(Page.Screenshot,back);
        Picture("art/"+(ep.Still ?? ep.Bg));
    }

    private void StartCabinet(Cartridge c,bool fromStory)
    {
        if (c.Kind == "gdscript")
        {
            Confirm(F("pluginTrust",c.Title,c.Id), () => OpenPlugin(c,fromStory),
                () => BackToChallenge(fromStory));
            return;
        }
        Cue("arcade");
        _surface.Hide();
        _cabinet=new Cabinet { TouchLayout = IsMobileLayout };
        AddChild(_cabinet);
        _cabinet.Start(c, score=>{
            CloseCabinet();
            ArcadeResult(c,fromStory,score);
        });
    }

    private void ArcadeResult(Cartridge c, bool fromStory, int score)
    {
        if(score>_profile.Best.GetValueOrDefault(c.Id)) { _profile.Best[c.Id]=score; Persist(); }
        if(fromStory) Settle(score);
        else { ArcadeMenu(_bank); if(score>0) Message(F("score",score)); }
    }

    private void BackToChallenge(bool fromStory)
    {
        if (!fromStory) { ArcadeMenu(_bank); return; }
        ShowLine(true);
        Advance();
    }

    private void CloseCabinet()
    {
        _cabinet.Hide();
        _cabinet.QueueFree();
        _cabinet=null;
        _surface.Show();
    }

    private void Settle(int? score)
    {
        _run.Settle(score);
        Save(0);
        if (_run.Current.Movie is string movie) PlayMovie(movie, () => ShowLine());
        else ShowLine();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if(_cabinet!=null) return;
        bool click=e is InputEventMouseButton {ButtonIndex:MouseButton.Left,Pressed:true};
        bool right=e is InputEventMouseButton {ButtonIndex:MouseButton.Right,Pressed:true};
        Key k=e is InputEventKey {Pressed:true,Echo:false} key ? key.Keycode : Key.None;
        if(!IsMobileLayout && k==Key.F11) { ToggleScreen(); if(_page==Page.Settings) Settings(); return; }
        if(_page==Page.Movie && (click || right || k is Key.Escape or Key.Enter or Key.Space)) { _escape(); return; }
        if(_page==Page.Screenshot && (click || k!=Key.None || right)) { _escape(); return; }
        if(k==Key.Escape || right)
        {
            if(_page==Page.Game) Settings();
            else _escape?.Invoke();
            return;
        }
        if(_page==Page.Home && k==Key.Enter) { NewGame(); return; }
        if(_page!=Page.Game) return;
        if(k is Key.Space or Key.Enter or Key.Right || click ||
            e is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.WheelDown}) Advance();
        else if(k is Key.Left or Key.Backspace ||
            e is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.WheelUp}) Undo();
        else if(k==Key.H) HideHud();
        else if(k==Key.F5 && _run.Hero!=null) Slots(true);
        else if(k==Key.F9) Slots(false);
    }
}
