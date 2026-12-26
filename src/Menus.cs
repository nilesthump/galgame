using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using AfterHours.Core;
using AfterHours.Arcade;

namespace AfterHours;

public partial class Main
{
    private const int MobileGamesPerPage = 5;
    private int _bank;

    private void Menu(Page page,string heading,Action back)
    {
        Screen(page,back);
        Picture("art/roof");
        Box(0,0,Width,Height,new("061221e6"));
        Box(89,60,9,57,Mint);
        Text(heading,126,42,990,90,43,Ivory,bold:true);
        Btn(T("back"),1311,53,200,64,back);
        Box(89,150,1422,1,Edge);
    }

    private void Confirm(string message,Action accept,Action cancel)
    {
        Screen(Page.Confirm,cancel);
        Picture("art/hall");
        Box(0,0,Width,Height,new("091828ce"));
        Box(300,273,1000,354,Glass,Edge,20);
        Text(message,335,317,930,107,28,Ivory,true,true);
        Btn(T("confirm"),490,482,289,70,accept,true);
        Btn(T("cancel"),821,482,289,70,cancel);
    }

    private void Pager(int page,int count,Action<int> change)
    {
        Btn(T("previous"),970,775,160,59,page>0?()=>change(page-1):null);
        Text(F("page",page+1,count),1130,780,210,46,21,Ivory,true);
        Btn(T("following"),1340,775,160,59,page<count-1?()=>change(page+1):null);
    }

    private void ArcadeMenu(int bank=0)
    {
        Cue("arcade");
        Menu(Page.Arcade,T("arcade"),Home);
        int errors=0;
        var games=Scan(e=>{ GD.PushWarning(e); errors++; });
        if (IsMobileLayout)
        {
            MobileArcade(games, bank, errors);
            return;
        }
        int count=Math.Max(1,(games.Count+3)/4);
        _bank=Math.Clamp(bank,0,count-1);
        Text(T("playing"),311,55,525,62,18,Mint);
        Btn(T("reload"),1063,53,215,64,()=>ArcadeMenu(_bank));
        int i=0;
        foreach(var c in games.Skip(4*_bank).Take(4))
        {
            int x=90+i%2*725,y=185+i/2*275;
            i++;
            var accent=c.External?Gold:Mint;
            Box(x,y,694,246,Glass,Edge,16);
            Box(x+26,y+22,9,24,accent);
            Text(c.Kind=="gdscript" ? T("plugin") : T(c.External?"extra":"builtin"),x+48,y+15,215,34,18,accent);
            Text(F("best",_profile.Best.GetValueOrDefault(c.Id)),x+415,y+14,238,38,19,Dim,true);
            Text(c.Title,x+29,y+58,634,52,31,Ivory,bold:true);
            Text(c.Description,x+29,y+110,634,48,19,Dim,wrap:true);
            Btn(T("run"),x+29,y+170,632,55,()=>StartCabinet(c,false),size:22).Name = "Play_" + c.Id;
        }
        Text(errors==0?T("library"):F("warn",errors),90,775,810,55,20,errors==0?Dim:Gold,wrap:true);
        Pager(_bank,count,ArcadeMenu);
    }

    private void MobileArcade(List<Cartridge> games, int bank, int errors)
    {
        // Leave one of six identical hit targets for importing, even on full pages.
        const int slots = MobileGamesPerPage, width = 456, height = 260;
        int pages = Math.Max(1, (games.Count + slots - 1) / slots);
        _bank = Math.Clamp(bank, 0, pages - 1);
        Btn(T("reload"), 1063, 53, 215, 64, () => ArcadeMenu(_bank));
        int i = 0;
        (int, int) Tile(int n) => (90 + n % 3 * 483, 175 + n / 3 * 282);
        foreach (var cart in games.Skip(slots * _bank).Take(slots))
        {
            var (x, y) = Tile(i++);
            var accent = cart.External ? Gold : Mint;
            var play = Btn("", x, y, width, height, () => StartCabinet(cart, false));
            play.Name = "Play_" + cart.Id;
            play.AccessibilityName = cart.Title;
            Box(x + 23, y + 22, 7, 23, accent);
            Text(T(cart.Kind == "gdscript" ? "plugin" : cart.External ? "extra" : "builtin"),
                 x + 43, y + 13, 210, 42, 23, accent);
            Text(F("best", _profile.Best.GetValueOrDefault(cart.Id)), x + 253, y + 13, 187, 42, 23, Dim, true);
            Text(cart.Title, x + 22, y + 54, width - 44, 52, 32, Ivory, bold:true);
            Text(cart.Description, x + 22, y + 102, width - 44, 84, 23, Dim, wrap:true);
            Text(T("run"), x + 22, y + 192, 245, 48, 26, accent);
            if (CanRemoveCartridge(cart))
                Btn(T("importRemove"), x + 306, y + 180, 133, 68, () => RemoveCartridge(cart));
        }
        var (left, top) = Tile(i);
        var add = Btn("", left, top, width, height, ImportCartridge);
        add.Name = "ImportCartridge";
        add.AccessibilityName = T("mobileImport");
        // Draw the symbol independently of the system font's full-width glyphs.
        Box(left + width / 2 - 40, top + 86, 80, 10, Mint, radius:5);
        Box(left + width / 2 - 5, top + 51, 10, 80, Mint, radius:5);
        Text(T("mobileImport"), left, top + 156, width, 60, 31, Ivory, true);
        Text(errors == 0 ? T("mobileLibrary") : F("warn", errors), 90, 770, 830, 72, 25,
             errors == 0 ? Dim : Gold, wrap:true);
        if (pages > 1) Pager(_bank, pages, ArcadeMenu);
    }

    private void Gallery()
    {
        Cue("loop");
        Menu(Page.Gallery,T("gallery"),Home);
        Btn(T("jukebox"),728,53,261,64,()=>Jukebox(),size:23);
        Btn(T("movies"),1010,53,261,64,Cinema,true);
        Text(F("progress",_profile.Endings.Count,Endings.Count),398,53,275,67,21,Mint,true);
        int i=0;
        foreach(var ep in Endings)
        {
            int x=90+i%4*359,y=191+i/4*317;
            bool open=_profile.Endings.Contains(ep.Ending.Id);
            Box(x,y,342,286,Glass,Edge,13);
            if(open) Picture("art/"+ep.Bg,x+8,y+8,326,182);
            else Text(F("ending",i+1),x+18,y+45,306,110,27,Dim,true);
            Btn(open?ep.Ending.Title:T("locked"),x+8,y+198,326,79,
                open?()=>ViewArt(ep,Gallery):null,size:21);
            i++;
        }
    }

    private void History(int p=0)
    {
        Menu(Page.Log,T("history"),Return);
        var past=_run.Past.Append(_run.At).Reverse().Skip(6*p).Take(6).Reverse();
        int y=168;
        foreach(var pt in past)
        {
            string[] l=_book.Nodes[pt.Node].Lines[pt.Line];
            Text(Speaker(l[0]),91,y,265,90,20,Accent(l[0]));
            Text(_run.Render(l[1]),370,y,1130,90,23,Ivory,wrap:true);
            Box(90,y+92,1421,1,Edge);
            y+=96;
        }
        Pager(p,(_run.Past.Count+6)/6,History);
    }

    private void Persist()
    {
        if(!_saves.Write("profile",_profile)) Message(T("saveFailed"));
    }

    private void Save(int i)
    {
        if(_run?.Hero==null) return;
        if(!_saves.Write(Saves.Key(i),_run.Snapshot())) Message(T("saveFailed"));
        else if(i!=0) Message(T("now"));
    }

    private bool CanLoad(int id)=> new Session(_book,_profile).Restore(_saves.Read<Slot>(Saves.Key(id)));

    private void Load(int i)
    {
        var resume=new Session(_book,_profile);
        var data=_saves.Read<Slot>(Saves.Key(i));
        if(!resume.Restore(data)) { Message(T("badSlot")); return; }
        void Continue()
        {
            _run=resume;
            ShowLine(true);
            Save(0);
        }
        if(resume.Hero!=null) { Continue(); return; }
        bool fromHome=_page==Page.Home;
        SignBadge(true, name => {
            if (!resume.Sign(name)) throw new InvalidOperationException();
            Continue();
            if(i!=0 && !_saves.Write(Saves.Key(i),data with { Hero=resume.Hero })) Message(T("saveFailed"));
        },()=>{ if(fromHome) Home(); else Slots(false); });
    }

    private void Slots(bool writing)
    {
        Menu(Page.Saves,T(writing?"save":"load"),Return);
        for(int i=0;i<=6;i++)
        {
            int index=i;
            int x=i==0?90:90+(i-1)%2*720;
            int y=i==0?175:315+(i-1)/2*142;
            int w=i==0?1416:696;
            string key=Saves.Key(i);
            var data=_saves.Read<Slot>(key);
            var preview=new Session(_book,_profile);
            bool valid=preview.Restore(data);
            string title=i==0?T("autoSlot"):F("slot",i);
            Box(x,y,w,123,Glass,Edge,10);
            if(valid) DrawScene(preview,x+9,y+9,172,105);
            int left=x+(valid?200:27);
            Text(title,left,y+6,106,34,20,i==0?Gold:Mint);
            if(valid)
            {
                Text(preview.Hero ?? T("badgeOld"),left+112,y+6,224,34,17,Ivory);
                Text(data.Saved.ToString("yyyy-MM-dd  HH:mm"),left,y+80,260,32,17,Dim);
            }
            Text(valid?preview.Render(preview.Current.Chapter):T(_saves.Exists(key)?"badSlot":"empty"),
                left,y+39,w-(left-x)-150,41,22,Ivory);
            Action Write=()=>{ Return(); Save(index); };
            if(writing && i>0) Btn(T("save"),x+w-139,y+29,120,64,
                valid?()=>Confirm(T("overwrite"),Write,()=>Slots(true)):Write,size:20);
            if(!writing) Btn(T("load"),x+w-139,y+29,120,64,valid?()=>Load(index):null,size:20);
        }
        Text(T("saveNote"),95,770,1400,58,19,Dim,wrap:true);
    }

    private void SetScreen() => GetWindow().Mode = _profile.Fullscreen ?
        Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;

    private void ToggleScreen()
    {
        _profile.Fullscreen=!_profile.Fullscreen;
        SetScreen();
        Persist();
    }

    private void Settings()
    {
        Menu(Page.Settings,T("options"),Return);
        Box(175,210,1250,410,Glass,Edge,20);
        void Row(string key,int y,string val,Action<int> set)
        {
            Text(T(key),240,y,378,62,27,Ivory);
            Btn("−",852,y,84,62,()=>{set(-1);Persist();Settings();});
            Text(val,942,y,307,62,26,Mint,true);
            Btn("+",1255,y,84,62,()=>{set(1);Persist();Settings();});
        }
        Row("volume",264,(_profile.Music*10)+"%",d=>{_profile.Music=Math.Clamp(_profile.Music+d,0,10);ChangeVolume();});
        Row("speed",382,T("speeds").Split('|')[_profile.Speed],d=>_profile.Speed=(_profile.Speed+d+4)%4);
        if (IsMobileLayout)
            Text(T("mobileKeys"),205,495,1190,92,26,Dim,true,true);
        else
        {
            Row("screen",500,T(_profile.Fullscreen?"on":"off"),d=>{_profile.Fullscreen=!_profile.Fullscreen;SetScreen();});
            Text(T("keys"),109,650,1382,48,20,Dim,true);
        }
        if(_run!=null)
        {
            Btn(T("resume"),299,750,310,72,Return,true);
            Btn(T("home"),645,750,310,72,()=>{Save(0);Home();});
            Btn(T("quit"),991,750,310,72,Quit);
        }
    }
}
