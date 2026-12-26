using AfterHours.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AfterHours;

public partial class Main
{
    private sealed class Track(AudioStreamPlayer player)
    {
        public readonly AudioStreamPlayer Player = player;
        public float StartPower, Power;
    }

    private const float FadeSeconds = 1.25f;
    private readonly Dictionary<string,Track> _tracks = new();
    private string _cue;
    private float _fade;

    private void LoadMusic()
    {
        foreach (string key in _words.Keys.Where(k=>k.StartsWith("track.",StringComparison.Ordinal)))
        {
            string id=key["track.".Length..];
            string path=Book.MusicPath(_root,id);
            var song=File.Exists(path) ? AudioStreamOggVorbis.LoadFromFile(path) : null;
            if (song==null || song.GetLength()<=0)
            {
                if (_smoke) throw new InvalidDataException(path);
                GD.PushWarning(path);
                continue;
            }
            song.Loop=true;
            var player=new AudioStreamPlayer { Stream=song, VolumeLinear=0 };
            AddChild(player);
            _tracks.Add(id,new Track(player));
        }
    }

    // A new request during a fade starts from the current mix. Repeating the
    // same cue (line advance, options, movie to reaction) never restarts it.
    private void Cue(string id)
    {
        if (!_tracks.TryGetValue(id,out var next)) return;
        if (_cue==id) return;
        foreach (var track in _tracks.Values) track.StartPower=track.Power;
        _cue=id;
        _fade=0;
        if (!next.Player.Playing) next.Player.Play();
    }

    private void FadeMusic(float seconds)
    {
        if (_cue==null || _fade>=1) return;
        _fade=Math.Min(1,_fade+seconds/FadeSeconds);
        float t=Mathf.SmoothStep(0f,1f,_fade);
        foreach (var (id,track) in _tracks)
        {
            track.Power=Mathf.Lerp(track.StartPower,id==_cue ? 1f : 0f,t);
            if (_fade>=1 && id!=_cue && track.Player.Playing) track.Player.Stop();
        }
        ChangeVolume();
    }

    private void ChangeVolume()
    {
        foreach (var track in _tracks.Values)
            track.Player.VolumeLinear=Mathf.Sqrt(track.Power)*(_profile.Music/16f);
    }

    private void StopMusicAndQuit()
    {
        // Let the audio thread release all voices, including outgoing fades,
        // before the scene tree disposes the Ogg streams.
        var tree=GetTree();
        foreach (var track in _tracks.Values) track.Player.Stop();
        QueueFree();
        tree.CreateTimer(0.25).Timeout+=()=>tree.Quit();
    }

    private void Jukebox(int page=0)
    {
        Menu(Page.Gallery,T("jukebox"),Gallery);
        const int count=12;
        int i=0;
        foreach (var (id,track) in _tracks.Skip(page*count).Take(count))
        {
            int x=90+(i%3)*480, y=193+(i/3)*140;
            bool selected=id==_cue;
            int duration=(int)Math.Round(track.Player.Stream.GetLength());
            Text(F(selected ? "trackNow" : "trackTime",page*count+i+1,duration/60,duration%60),
                x+8,y,434,36,18,selected ? Gold : Dim);
            Btn(T($"track.{id}"),x,y+40,450,72,()=>{Cue(id); Jukebox(page);},selected,24);
            i++;
        }
        if (_tracks.Count>count) Pager(page,(_tracks.Count+count-1)/count,Jukebox);
    }

    private void SmokeMusic()
    {
        void Check(bool ok)
        {
            if (!ok) throw new InvalidDataException("music: "+_cue);
        }
        Check(_cue==_run.Current.Bgm && _tracks.ContainsKey("loop") && _tracks.ContainsKey("arcade"));
        FadeMusic(FadeSeconds);
        var first=_tracks[_cue];
        ShowLine(true);
        Check(_fade==1 && first.Player.Playing);
        Cue("arcade");
        FadeMusic(FadeSeconds/2);
        Check(first.Power>0 && _tracks["arcade"].Power>0);
        int volume=_profile.Music;
        _profile.Music=0;
        ChangeVolume();
        Check(_tracks.Values.All(t=>t.Player.VolumeLinear<0.0001f));
        _profile.Music=volume;
        Jukebox();
        Check(_surface.GetChildren().OfType<Button>().Any(b=>b.Text==T("track.loop")));
        foreach (var (id,track) in _tracks)
        {
            Cue(id);
            FadeMusic(FadeSeconds);
            Check(track.Player.Playing && track.Player.VolumeLinear>0 &&
                track.Player.Stream is AudioStreamOggVorbis { Loop:true } &&
                _tracks.Values.Count(t=>t.Player.Playing)==1);
        }
        Return();
        Check(_cue==_run.Current.Bgm);
        GD.Print("AFTERHOURS_MUSIC_OK ",_tracks.Count);
    }
}
