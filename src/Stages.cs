using System.Collections.Generic;
using AfterHours.Arcade;
using AfterHours.Core;
using Godot;
using System;

namespace AfterHours;

public partial class Main
{
    private int _stageCursor;
    private Cartridge _stageCard;
    private Button[] _stageButtons;

    private void OpenStages(Cartridge cart, int focus = 0)
    {
        Menu(Page.Stages, cart.Title, () => ArcadeMenu(_bank));
        _stageCard = cart;
        int cleared = _profile.Cleared(cart.Id);
        int unlocked = Math.Min(Profile.StageCount, cleared + 1);
        _stageButtons = new Button[unlocked];
        var color = cart.FreePlay switch { "cable" => Mint, "dash" => Gold, _ => new Color("8bcaff") };
        Text(T($"free.{cart.FreePlay}"), 92, 171, 1080, 62, 26, Ivory);
        Text(F("stageAll", cleared, Profile.StageCount), 1142, 171, 358, 62, 26, color, true);
        for (int i = 0; i < Profile.StageCount; i++)
        {
            int stage = i + 1;
            int x = 90 + i % 3 * 483, y = 256 + i / 3 * 242;
            int best = _profile.StageScore(cart.Id, stage);
            bool available = stage <= unlocked;
            string name = T($"stage.{cart.FreePlay}.{stage}");
            var b = Btn("", x, y, 456, 216, available ? () => PlayStage(cart, stage) : null);
            b.Name = "Stage_" + stage;
            b.AccessibilityName = F("stageNumber", stage) + " " + name;
            if (available) _stageButtons[i] = b;
            var accent = available ? color : new Color("688498");
            Box(x+27,y+26,5,25,accent,radius:2);
            Text(F("stageNumber",stage),x+43,y+14,178,48,22,accent);
            Text(name,x+26,y+57,260,66,35,available ? Ivory : Dim,bold:true);
            Text(!available ? T("stageLocked") : best > 0 ? F("stageReplay",best) : T("stageNew"),
                x+28,y+142,236,51,23,available ? best > 0 ? Gold : color : Dim);
            var art = Put(new Control(),x+268,y+30,158,156);
            art.Draw += () => DrawStageIcon(art,cart.FreePlay,stage,accent);
            if (!available) art.Modulate = new Color(1,1,1,.55f);
        }
        Text(T("stageHint"),90,765,1070,72,25,Dim,wrap:true);
        if (!IsMobileLayout) Text(T("stageKeyboard"),1135,765,375,72,21,Dim,true);
        HighlightStage(focus == 0 ? unlocked-1 : Math.Clamp(focus-1,0,unlocked-1));
    }

    private void HighlightStage(int index)
    {
        if ((uint)index >= _stageButtons.Length) return;
        _stageCursor = index;
        for (int i=0; i<_stageButtons.Length; i++)
        {
            var style = Style(i==index ? new Color("133545") : Panel, i==index ? Mint : Edge);
            if (i==index) style.SetBorderWidthAll(3);
            _stageButtons[i].AddThemeStyleboxOverride("normal",style);
        }
    }

    private void StageKey(Key key)
    {
        switch (key)
        {
            case Key.Left: case Key.A: HighlightStage(_stageCursor - 1); break;
            case Key.Right: case Key.D: HighlightStage(_stageCursor + 1); break;
            case Key.Up: case Key.W: HighlightStage(_stageCursor - 3); break;
            case Key.Down: case Key.S: HighlightStage(_stageCursor + 3); break;
            case Key.Space: case Key.Enter: case Key.KpEnter: PlayStage(_stageCard,_stageCursor + 1); break;
        }
    }

    private static void DrawStageIcon(Control art, string kind, int stage, Color ink)
    {
        void Line(Vector2 a, Vector2 b, float width = 3) => art.DrawLine(a,b,ink,width,true);
        void Light(Vector2 p, float radius)
        {
            art.DrawCircle(p,radius+6,new Color(ink,.13f),true,-1,true);
            art.DrawCircle(p,radius,ink,true,-1,true);
        }
        if (kind=="tide")
        {
            for (int i=0;i<9;i++)
            {
                Vector2 p = new(31+i%3*48,30+i/3*48);
                bool on = (i*5+stage*2)%9<5;
                if (on) Light(p,16);
                else art.DrawCircle(p,16,ink,false,2,true);
                Vector2 axis = stage>=3 && (i+stage)%3==0 ? new(7,7) : new(10,0);
                for (int j=0;j<2;j++,axis=axis.Orthogonal())
                    art.DrawLine(p-axis,p+axis,on?Navy:ink,3,true);
            }
        }
        else if (kind=="dash")
        {
            for (int i=0;i<5;i++)
            {
                Vector2 p = new(15+i*32,14+((i+stage)%3)*21);
                if (i==(stage+1)%5) { Light(p,7); continue; }
                Line(p-Vector2.Right*11,p+Vector2.Right*11,5);
            }
            var nose = new Vector2(79,78);
            art.DrawColoredPolygon(new[] { nose,nose+new Vector2(-29,58),nose+new Vector2(0,43) },Ivory);
            art.DrawColoredPolygon(new[] { nose,nose+new Vector2(29,58),nose+new Vector2(0,43) },ink);
            Line(nose+new Vector2(0,52),nose+new Vector2(0,71),4);
        }
        else
        {
            Vector2 p = new(8,20);
            Light(p,7);
            int bends = 2 + (stage-1)/2;
            for (int i=0;i<bends;i++)
            {
                Vector2 q = new(30+((stage+i*3)%6)*18,p.Y);
                Vector2 next = new(q.X,20+(i+1)*116f/bends);
                Line(p,q,5); Line(q,next,5); Light(q,5); Light(next,5);
                p=next;
            }
            Line(p,new(148,136),5);
            Light(new(148,136),7);
        }
    }

    private void PlayStage(Cartridge cart, int stage)
    {
        if (_cabinet != null || stage is < 1 or > Profile.StageCount || stage > _profile.Cleared(cart.Id)+1) return;
        _surface.Hide();
        _cabinet = new Cabinet { TouchLayout=IsMobileLayout };
        AddChild(_cabinet);
        _cabinet.StartStage(cart, stage, T($"stage.{cart.FreePlay}.{stage}"), score => {
            if (!_profile.RecordStage(cart.Id,stage,score)) return;
            _profile.Best[cart.Id] = Math.Max(_profile.Best.GetValueOrDefault(cart.Id),score);
            Persist();
        }, next => {
            CloseCabinet();
            if (next) PlayStage(cart,stage+1);
            else OpenStages(cart,stage);
        });
    }
}
