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
    private bool _showingCg;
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
        _showingCg = ep.ShowingCg(_run.At.Line);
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
        Btn(T("prev"),100,782,145,53,_run.Past.Count>0 ? Undo : null,size:19);
        Btn(T("manual"),257,782,140,53,_run.Hero==null ? null : ()=>Slots(true),size:19);
        Btn(T("quickload"),409,782,140,53,()=>Slots(false),size:19);
        Btn(T("history"),561,782,132,53,()=>History(),size:19);
        Btn(T("hide"),705,782,120,53,HideHud,size:19);
        Btn(T(_auto?"stop":"auto"),837,782,140,53,ToggleAuto,size:19);
        DialogueControls(989,782,100,148,53,19);
        Btn(T("next"),1261,782,239,53,Advance,true,22);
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
        Btn(T("prev"),53,755,167,98,_run.Past.Count>0 ? Undo : null,size:27);
        Btn(T("save"),232,755,125,98,_run.Hero==null ? null : ()=>Slots(true),size:27);
        Btn(T("load"),369,755,125,98,()=>Slots(false),size:27);
        Btn(T("history"),506,755,165,98,()=>History(),size:27);
        Btn(T("mobileHide"),683,755,122,98,HideHud,size:27);
        Btn(T(_auto?"stop":"auto"),817,755,175,98,ToggleAuto,size:27);
        DialogueControls(1004,755,122,175,98,27);
        Btn(T("next"),1325,755,222,98,Advance,true,32);
    }

    private void DialogueControls(int x, int y, int rateWidth, int skipWidth, int h, int size)
    {
        if (_showingCg)
        {
            Text(T("playbackStill"),x,y,rateWidth+12+skipWidth,h,size,Dim,true);
            return;
        }
        string Rate() => F("playbackRate",_profile.PlaybackRate);
        Button speed = null;
        speed = Btn(Rate(),x,y,rateWidth,h,() =>
        {
            _profile.CyclePlaybackRate();
            speed.Text = Rate();
            Persist();
        },size:size+2);
        speed.Name = "PlaybackRate";
        speed.TooltipText = T("playbackTip");
        speed.AccessibilityName = T("playbackTip");
        Btn(T("skipSession"),x+rateWidth+12,y,skipWidth,h,
            _run.Last && _run.Current.Ending != null ? null : AskSkipSession,size:size).Name = "SkipSession";
    }

    private void AskSkipSession()
    {
        if (_page != Page.Game || _showingCg) return;
        var ep = _run.Current;
        var question = ep.Choices != null ? T("skipChoices") :
            ep.Signature && _run.Hero == null ? T("skipName") :
            ep.Arcade != null ? T("skipChallenge") :
            ep.Ending != null ? T("skipEnding") : T("skipQuestion");
        int visible = _speech.VisibleCharacters;
        float clock = _clock;
        void Cancel()
        {
            ShowLine(true);
            _clock = clock;
            _speech.VisibleCharacters = visible;
        }
        void Skip()
        {
            if (_page != Page.Confirm) return;
            _run.SkipToBoundary();
            if (ep.Ending != null) { ShowLine(true); return; }
            AdvanceBoundary();
        }
        Screen(Page.Confirm,Cancel);
        DrawScene(_run);
        Box(0,0,Width,Height,new("041020bc"));
        Box(282,258,1036,384,Glass,Edge,20);
        Text(question,326,ep.WarnOnSkip?298:340,948,86,31,Ivory,true,true);
        if (ep.WarnOnSkip)
            Text(T("skipWarning"),326,389,948,65,28,new("ff776f"),true,bold:true).Name="SkipWarning";
        Btn(T("skipCancel"),465,494,314,86,Cancel,size:27);
        Btn(T("skipAccept"),821,494,314,86,Skip,true,27);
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
        if(!_run.Undo()) return;
        _auto=false;
        ShowLine(true);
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
        _clock+=(float)delta * (_showingCg ? 1 : _profile.PlaybackRate);
        int rate=Rates[_profile.Speed];
        if(_speech.VisibleCharacters>=0)
        {
            int amount=(int)(_clock*rate);
            _speech.VisibleCharacters = amount>=_speech.GetTotalCharacterCount() ? -1 : amount;
        }
        if(_auto && _clock>Book.AutoSeconds(_speech.Text,rate)) Advance();
    }

    private void Advance()
    {
        if(_page!=Page.Game) return;
        if(_speech.VisibleCharacters>=0) { _speech.VisibleCharacters=-1; return; }
        AdvanceBoundary();
    }

    private void AdvanceBoundary()
    {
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
        if (!fromStory && c.FreePlay != "") { OpenStages(c); return; }
        PlayFixed(c, fromStory);
    }

    private void PlayFixed(Cartridge c, bool fromStory)
    {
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

    private void Back()
    {
        if(_page==Page.Game) Settings();
        else _escape?.Invoke();
    }

    private void HandleButtonRightClick(InputEvent e)
    {
        if(_cabinet!=null || _plugin!=null) return;
        if(e is not InputEventMouseButton {ButtonIndex:MouseButton.Right,Pressed:true}) return;
        GetViewport().SetInputAsHandled();
        Back();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        Key k=e is InputEventKey {Pressed:true,Echo:false} key ? key.Keycode : Key.None;
        if(!IsMobileLayout && k==Key.F11) { ToggleScreen(); if(_page==Page.Settings) Settings(); return; }
        if(_cabinet!=null) return;
        if(k==Key.KpEnter) k=Key.Enter;
        bool click=e is InputEventMouseButton {ButtonIndex:MouseButton.Left,Pressed:true};
        bool right=e is InputEventMouseButton {ButtonIndex:MouseButton.Right,Pressed:true};
        if(k==Key.Escape || right) { Back(); return; }
        if(_page==Page.Movie && (click || k is Key.Enter or Key.Space)) { _escape(); return; }
        if(_page==Page.Screenshot && (click || k!=Key.None)) { _escape(); return; }
        if(_page==Page.Stages) { StageKey(k); return; }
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
