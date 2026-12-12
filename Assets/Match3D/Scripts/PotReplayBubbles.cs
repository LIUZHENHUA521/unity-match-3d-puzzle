using System.Collections.Generic;
using UnityEngine;

// Older match events have no tile id. The centre shrinks to zero and remains
// visible briefly after the two outside tiles have been recycled.
internal sealed class PotReplayBubbles {
    struct Sample {
        public float time;
        public Vector3 point;
        public bool used;
    }
    readonly List<Sample> cues=new List<Sample>();

    public PotReplayBubbles(PotReplayData data,Vector2 recordedTray) {
        var matches=new List<float>();
        foreach(var e in data.events)
            if(e.type=="match" && e.t>=0 && e.t<=data.duration)matches.Add(e.t);
        if(matches.Count==0)return;
        matches.Sort();
        var last=new Dictionary<int,Sample>();
        var zeros=new List<Sample>();
        var hidden=new List<Sample>();
        var done=new HashSet<int>();
        foreach(var frame in data.frames) {
            if(!frame.orthographic || frame.cameraSize<=0)continue;
            var inverse=Quaternion.Inverse(frame.cameraRotation);
            foreach(var pose in frame.items) {
                if(pose.zone!=3 || done.Contains(pose.id))continue;
                if(!pose.visible) {
                    // V1 sampled at intervals and can skip the zero-scale frame entirely.
                    if(last.TryGetValue(pose.id,out var previous)) {
                        previous.time=frame.t;
                        hidden.Add(previous);
                        done.Add(pose.id);
                    }
                    continue;
                }
                var p=inverse*(pose.p-frame.cameraPosition);
                if(Mathf.Abs(p.z-1.58f)>.05f)continue;
                p.x/=2*frame.cameraSize;
                p.y/=2*frame.cameraSize;
                if(recordedTray.x>0) {
                    if(Mathf.Abs(p.y-recordedTray.y)>recordedTray.x)continue;
                    // Recent recordings already lift the centre. Anchor the film at
                    // the tray in both generations so its rise isn't applied twice.
                    p.y=recordedTray.y;
                }
                var sample=new Sample{time=frame.t,point=p};
                if(pose.s.sqrMagnitude<.000001f) {
                    zeros.Add(sample);
                    done.Add(pose.id);
                } else last[pose.id]=sample;
            }
        }
        int zeroIndex=0,hiddenIndex=0;
        for(int i=0;i<matches.Count;i++) {
            float t=matches[i];
            float until=t+.25f;
            if(i+1<matches.Count && matches[i+1]>t)until=Mathf.Min(until,matches[i+1]);
            if(Take(zeros,ref zeroIndex,t,until,0,out var point) ||
               Take(hidden,ref hiddenIndex,t,t+.25f,ItemFlightMotion.FinalRemovalDelay,out point))
                cues.Add(new Sample{time=t,point=point});
        }
    }

    // Events use the clock before LateUpdate captures the associated pose.
    // Consume each centre once even when multiple matches share a frame.
    static bool Take(List<Sample> samples,ref int first,float t,float until,float delay,out Vector3 point) {
        while(first<samples.Count && samples[first].time<t-.001f)first++;
        int best=-1;
        float distance=float.MaxValue;
        for(int i=first;i<samples.Count && samples[i].time<=until;i++) {
            var sample=samples[i];
            float diff=Mathf.Abs(sample.time-t-delay);
            if(!sample.used && diff<distance){best=i;distance=diff;}
        }
        if(best<0){point=default;return false;}
        var chosen=samples[best];
        chosen.used=true;
        samples[best]=chosen;
        point=chosen.point;
        return true;
    }

    public void Apply(float time,Camera camera,PotReplayTray tray) {
        PotBubbleEffect.ClearAll();
        int lo=0,hi=cues.Count;
        while(lo<hi) {
            int mid=(lo+hi)/2;
            if(cues[mid].time<time-PotBubbleEffect.BurstSeconds)lo=mid+1;
            else hi=mid;
        }
        for(int i=lo;i<cues.Count && cues[i].time<=time+PotBubbleEffect.FormSeconds;i++) {
            var cue=cues[i];
            var p=cue.point;
            p.x*=2*camera.orthographicSize;
            p.y*=2*camera.orthographicSize;
            var position=camera.transform.TransformPoint(p);
            var scale=Vector3.one;
            tray.Apply(ref position,ref scale,false);
            PotBubbleEffect.ReplayAt(camera,position,time,cue.time);
        }
    }
}
