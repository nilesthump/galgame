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

    private void ShowLine(bool instant=false)
    {
        Screen(Page.Game);
        _clock=0;
        Episode ep = _run.Current;
        string speaker=_run.Line[0];
        bool portrait = speaker is not ("" or "hero") && !ep.Bg.StartsWith("cg_");
        Color color=Accent(speaker);
        Picture("art/"+ep.Bg);
        Box(48,34,472,61,Glass,Edge,9);
        Box(48,48,5,33,Mint);
        Text(ep.Chapter,74,36,425,58,22,Ivory);
        Btn(T("options"),1424,34,128,58,Settings);
        Box(48,599,1504,259,new("071425f4"),Edge,17);
        int x=portrait ? 344 : 100;
        if(portrait)
        {
            Box(87,516,229,307,Glass,color,8);
            Picture("faces/"+speaker,91,520,221,299);
        }
        Text(T("who."+speaker),x,616,560,52,29,color,bold:true);
        Text(F("page",_run.At.Line+1,ep.Lines.Length),1348,619,188,42,18,Dim,true);
        _speech=Text(_run.Line[1],x,668,1498-x,96,29,Ivory,wrap:true);
        if(!instant && Rates[_profile.Speed]!=0) _speech.VisibleCharacters=0;
        int left=342;
        Btn(T("prev"),left,782,138,53,_run.Past.Count>0 ? Undo : null,size:19);
        Btn(T("manual"),left+150,782,134,53,()=>Slots(true),size:19);
        Btn(T("quickload"),left+296,782,134,53,()=>Slots(false),size:19);
        Btn(T("history"),left+442,782,134,53,()=>History(),size:19);
        Btn(T("hide"),left+588,782,130,53,HideHud,size:19);
        Btn(T(_auto?"stop":"auto"),left+730,782,160,53,ToggleAuto,size:19);
        Btn(T("next"),1282,782,229,53,Advance,true,22);
    }

    private void ToggleAuto()
    {
        _auto=!_auto;
        ShowLine(true);
    }

    private void HideHud()
    {
        Screen(Page.Screenshot,Return);
        Picture("art/"+_run.Current.Bg);
    }

    private void Undo()
    {
        _auto=false;
        if(_run.Undo()) ShowLine(true);
    }

    public override void _Process(double delta)
    {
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
        if(_auto && _clock>1.4f+_speech.Text.Length/(float)(rate>0?Math.Min(rate,21):21)) Advance();
    }

    private void Advance()
    {
        if(_page!=Page.Game) return;
        if(_speech.VisibleCharacters>=0) { _speech.VisibleCharacters=-1; return; }
        if(_run.Step())
        {
            ShowLine();
            if(_run.At.Line==0) Save(0);
            return;
        }
        var ep=_run.Current;
        if(ep.Ending!=null) { Finish(); return; }
        Screen(Page.Prompt,Return);
        Picture("art/"+ep.Bg);
        Box(0,0,Width,Height,new("020b1e9f"));
        Text(ep.Chapter,100,132,1400,48,25,Mint,true);
        if(ep.Arcade!=null)
        {
            Save(0);
            var cart=Scan().FirstOrDefault(c=>c.Id==ep.Arcade.Id);
            Text(cart?.Title ?? T("missingGame"),100,242,1400,92,52,Ivory,true);
            Text(cart?.Description ?? F("missingHint",ep.Arcade.Id),100,348,1400,68,27,Dim,true);
            Btn(T("run"),495,480,610,76,cart!=null ? ()=>StartCabinet(cart,true) : null,true);
            Btn(T("skip"),495,582,610,66,()=>Settle(false),size:21);
        }
        else
        {
            Text(T("choice"),100,193,1400,78,39,Ivory,true);
            int y=315;
            foreach(var option in _run.Available)
            {
                Btn(option.Text,214,y,1172,82,()=>{
                    _run.Choose(option); ShowLine(); Save(0);
                },size:26);
                y+=106;
            }
        }
        Btn(T("prev"),690,789,220,58,Return);
    }

    private void Finish()
    {
        _run.Unlock();
        Screen(Page.Ending,Home);
        Persist();
        Save(0);
        var ep=_run.Current;
        Picture("art/"+ep.Bg);
        Box(0,576,Width,324,new("041020df"));
        Text(F("ending",Endings.IndexOf(ep)+1),100,584,1400,56,22,Mint,true);
        Text(ep.Ending.Title,80,643,1440,80,48,Ivory,true,bold:true);
        Btn(T("replay"),474,754,308,70,()=>ViewArt(ep,Finish));
        Btn(T("home"),818,754,308,70,Home,true);
    }

    private void ViewArt(Episode ep, Action back)
    {
        Screen(Page.Screenshot,back);
        Picture("art/"+ep.Bg);
    }

    private void StartCabinet(Cartridge c,bool fromStory)
    {
        if (c.Kind == "gdscript")
        {
            Confirm(F("pluginTrust",c.Title,c.Id), () => OpenPlugin(c,fromStory),
                () => BackToChallenge(fromStory));
            return;
        }
        _surface.Hide();
        _cabinet=new Cabinet();
        AddChild(_cabinet);
        _cabinet.Start(c, score=>{
            CloseCabinet();
            ArcadeResult(c,fromStory,score);
        });
    }

    private void ArcadeResult(Cartridge c, bool fromStory, int score)
    {
        if(score>_profile.Best.GetValueOrDefault(c.Id)) { _profile.Best[c.Id]=score; Persist(); }
        if(fromStory) Settle(score>=60);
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

    private void Settle(bool win)
    {
        _run.Settle(win);
        ShowLine();
        Save(0);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if(_cabinet!=null) return;
        bool click=e is InputEventMouseButton {ButtonIndex:MouseButton.Left,Pressed:true};
        bool right=e is InputEventMouseButton {ButtonIndex:MouseButton.Right,Pressed:true};
        Key k=e is InputEventKey {Pressed:true,Echo:false} key ? key.Keycode : Key.None;
        if(k==Key.F11) { ToggleScreen(); if(_page==Page.Settings) Settings(); return; }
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
        else if(k==Key.F5) Slots(true);
        else if(k==Key.F9) Slots(false);
    }
}
