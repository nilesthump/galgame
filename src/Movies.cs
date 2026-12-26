using Godot;
using System;
using System.IO;
using System.Linq;

namespace AfterHours;

public partial class Main
{
    private string[] Clips => _book.Nodes.Values.Select(n=>n.Movie).Where(m=>m!=null)
        .Distinct().Order(StringComparer.Ordinal).ToArray();

    private void Cinema()
    {
        Cue("loop");
        Menu(Page.Gallery,T("movies"),Gallery);
        int i=0;
        foreach (var clip in Clips)
        {
            int x=92+(i%2)*723,y=185+i/2*126;
            bool open=_profile.Movies.Contains(clip);
            var actor=clip.Split('_')[0];
            Box(x,y,690,108,Glass,Edge);
            Text(T("who."+actor),x+26,y+14,193,78,26,Accent(actor),bold:true);
            Btn(open ? T($"movie.{clip}") : T("locked"),x+226,y+17,442,74,
                open ? ()=>PlayMovie(clip,Cinema) : null,size:23);
            i++;
        }
    }

    // Play external files directly. Persist the result first so a load resumes
    // on the first reaction line, including when a clip was interrupted.
    private void PlayMovie(string clip, Action resume)
    {
        string path=Path.Combine(_root,"assets","video",clip+".ogv").Replace('\\','/');
        if (!File.Exists(path))
        {
            if (_smoke) throw new FileNotFoundException(path);
            resume();
            Message(T("movieMissing"));
            return;
        }
        Cue(_book.Nodes.Values.First(n => n.Movie == clip).Bgm);
        Screen(Page.Movie);
        Box(0,0,Width,Height,Colors.Black);
        var video=Put(new VideoStreamPlayer {
            Stream=new VideoStreamTheora { File=path }, Expand=true
        },0,0,Width,Height);
        bool closed=false;
        void Done()
        {
            if (closed) return;
            closed=true;
            video.Stop();
            resume();
        }
        _escape=Done;
        video.Finished+=Done;
        video.Play();
        if (!video.IsPlaying())
        {
            if (_smoke) throw new InvalidDataException(path);
            Done();
            Message(T("movieMissing"));
            return;
        }
        if (_profile.Movies.Add(clip)) Persist();
        if (IsMobileLayout) Btn(T("movieSkip"),1310,777,242,93,Done,size:31);
        else Btn(T("movieSkip"),1364,816,180,54,Done,size:19);
        // Broken streams may never emit Finished.
        GetTree().CreateTimer(15, processAlways:false).Timeout+=() => {
            if (closed) return;
            if (_smoke) GetTree().Quit(1);
            else Done();
        };
    }

    // Let each real clip reach Finished once. The watchdog above fails CI
    // when a decoder starts but cannot finish a clip.
    private void SmokeMovie()
    {
        var clips=Clips;
        if (clips.Length==0) throw new InvalidDataException(nameof(Clips));
        int index=0;
        void Next()
        {
            if (index>0) GD.Print("AFTERHOURS_MOVIE_OK ",clips[index-1]);
            if (index<clips.Length)
            {
                PlayMovie(clips[index++],Next);
                return;
            }
            Cinema();
            Home();
            GD.Print("AFTERHOURS_OK");
            StopMusicAndQuit();
        }
        Next();
    }
}
