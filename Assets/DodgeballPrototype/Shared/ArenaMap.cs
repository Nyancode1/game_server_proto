using System;

namespace DodgeballPrototype
{
    [Serializable]
    public struct ArenaBox
    {
        public string name;
        public V3 center, size;
        public bool platform;
        public ArenaBox(string name, V3 center, V3 size, bool platform = false)
        { this.name = name; this.center = center; this.size = size; this.platform = platform; }
        public V3 Min { get { return center - size * .5f; } }
        public V3 Max { get { return center + size * .5f; } }
    }

    [Serializable]
    public struct ArenaRamp
    {
        public string name;
        public float x, startZ, endZ, width, height;
        public ArenaRamp(string name,float x,float startZ,float endZ,float width,float height)
        {this.name=name;this.x=x;this.startZ=startZ;this.endZ=endZ;this.width=width;this.height=height;}
        public float Slope {get{return height/(endZ-startZ);}}
        public float SurfaceHeight(float z){return V3.Clamp((z-startZ)/(endZ-startZ),0,1)*height;}
        public bool Contains(float px,float z,float padding=0)
        {return Math.Abs(px-x)<=width*.5f+padding&&z>=Math.Min(startZ,endZ)-padding&&z<=Math.Max(startZ,endZ)+padding;}
    }

    // The visible Unity arena and the independent socket server use the same collision geometry.
    public static class ArenaMap
    {
        public const float PlayerRadius = .42f, PlayerHeight = 1.8f, BallRadius = .35f, HalfSize=22f;
        public static readonly ArenaBox[] Boxes = {
            new ArenaBox("North boundary", new V3(0, 2, HalfSize), new V3(HalfSize*2+1, 4, 1)),
            new ArenaBox("South boundary", new V3(0, 2, -HalfSize), new V3(HalfSize*2+1, 4, 1)),
            new ArenaBox("West boundary", new V3(-HalfSize, 2, 0), new V3(1, 4, HalfSize*2-1)),
            new ArenaBox("East boundary", new V3(HalfSize, 2, 0), new V3(1, 4, HalfSize*2-1)),
            new ArenaBox("West cover", new V3(-4, 1.5f, -1), new V3(1, 3, 5)),
            new ArenaBox("East cover", new V3(4, 1.5f, 1), new V3(1, 3, 5)),
            new ArenaBox("North cover", new V3(-.5f, 1.2f, 6), new V3(4, 2.4f, 1)),
            new ArenaBox("South cover", new V3(.5f, 1.2f, -6), new V3(4, 2.4f, 1)),
            new ArenaBox("West platform", new V3(-10, 1.2f, 3), new V3(5, 2.4f, 5), true),
            new ArenaBox("East platform", new V3(10, 1.2f, -3), new V3(5, 2.4f, 5), true),
            new ArenaBox("North lookout",new V3(0,1.2f,17),new V3(8,2.4f,4),true),
            new ArenaBox("South lookout",new V3(0,1.2f,-17),new V3(8,2.4f,4),true),
            new ArenaBox("West low barricade",new V3(-16,.5f,-10),new V3(5,1,1.25f),true),
            new ArenaBox("East low barricade",new V3(16,.5f,10),new V3(5,1,1.25f),true),
            new ArenaBox("West tower",new V3(-16,2,10),new V3(2.2f,4,2.2f)),
            new ArenaBox("East tower",new V3(16,2,-10),new V3(2.2f,4,2.2f)),
            new ArenaBox("West chicane",new V3(-18,1.6f,0),new V3(1.2f,3.2f,6)),
            new ArenaBox("West chicane arm",new V3(-16,1.6f,3),new V3(5.2f,3.2f,1.2f)),
            new ArenaBox("East chicane",new V3(18,1.6f,0),new V3(1.2f,3.2f,6)),
            new ArenaBox("East chicane arm",new V3(16,1.6f,-3),new V3(5.2f,3.2f,1.2f)),
            new ArenaBox("South jump block",new V3(-7,.45f,-16),new V3(2,.9f,2),true),
            new ArenaBox("South jump stack",new V3(-9,.9f,-18),new V3(2,1.8f,2),true),
            new ArenaBox("North jump block",new V3(7,.45f,16),new V3(2,.9f,2),true),
            new ArenaBox("North jump stack",new V3(9,.9f,18),new V3(2,1.8f,2),true)
        };
        public static readonly ArenaRamp[] Ramps = {
            new ArenaRamp("West ramp",-10,-4,.5f,3,2.4f),
            new ArenaRamp("East ramp",10,4,-.5f,3,2.4f),
            new ArenaRamp("North ramp",0,10.5f,15,3,2.4f),
            new ArenaRamp("South ramp",0,-10.5f,-15,3,2.4f)
        };
        public static readonly V3[] BallSpawns = {
            new V3(0,BallRadius+.05f,0), new V3(-7,BallRadius+.05f,-6), new V3(7,BallRadius+.05f,6),
            new V3(-10,2.4f+BallRadius+.05f,3), new V3(10,2.4f+BallRadius+.05f,-3),
            new V3(0,2.4f+BallRadius+.05f,17),new V3(0,2.4f+BallRadius+.05f,-17),
            new V3(-18,BallRadius+.05f,-16),new V3(18,BallRadius+.05f,16)
        };
        public static V3 Spawn(int id) { return new V3(id == 1 ? -12 : 12, 0, id == 1 ? -18 : 18); }

        public static bool SegmentBox(V3 from, V3 to, V3 min, V3 max, out float t)
        {
            float enter = 0, exit = 1;
            V3 d = to - from;
            if (!Slab(from.x,d.x,min.x,max.x,ref enter,ref exit) ||
                !Slab(from.y,d.y,min.y,max.y,ref enter,ref exit) ||
                !Slab(from.z,d.z,min.z,max.z,ref enter,ref exit)) { t = 1; return false; }
            t = enter; return true;
        }
        static bool Slab(float origin, float direction, float min, float max, ref float enter, ref float exit)
        {
            if (Math.Abs(direction) < .00001f) return origin >= min && origin <= max;
            float a = (min-origin)/direction, b = (max-origin)/direction;
            if (a>b) { float c=a; a=b; b=c; }
            enter = Math.Max(enter,a); exit=Math.Min(exit,b);
            return enter<=exit;
        }
        public static bool HitWall(V3 from, V3 to, float radius, out float nearest)
        {
            nearest = 1; bool hit = false; V3 e = new V3(radius,radius,radius);
            foreach (ArenaBox box in Boxes)
                if (SegmentBox(from,to,box.Min-e,box.Max+e,out float t) && t <= nearest)
                { nearest=t; hit=true; }
            foreach(var ramp in Ramps)
                if(SegmentRamp(from,to,ramp,radius,out float t)&&t<=nearest){nearest=t;hit=true;}
            if (to.y < radius && from.y >= radius)
            { float t=(from.y-radius)/(from.y-to.y); if(t<=nearest) {nearest=t;hit=true;} }
            return hit;
        }
        public static bool Clear(V3 from,V3 to) { return !HitWall(from,to,0,out _); }

        // A ramp is a convex wedge. Clip against its bounds and its sloping top plane.
        // Expanding each plane by the ball radius keeps fast throws from tunnelling through it.
        public static bool SegmentRamp(V3 from,V3 to,ArenaRamp ramp,float radius,out float t)
        {
            float enter=0,exit=1;V3 d=to-from;t=1;
            if(!Slab(from.x,d.x,ramp.x-ramp.width*.5f-radius,ramp.x+ramp.width*.5f+radius,ref enter,ref exit)||
               !Slab(from.y,d.y,-radius,ramp.height+radius,ref enter,ref exit)||
               !Slab(from.z,d.z,Math.Min(ramp.startZ,ramp.endZ)-radius,Math.Max(ramp.startZ,ramp.endZ)+radius,ref enter,ref exit))return false;
            float normalLength=(float)Math.Sqrt(1+ramp.Slope*ramp.Slope);
            float a=from.y-ramp.Slope*(from.z-ramp.startZ)-radius*normalLength;
            float b=to.y-ramp.Slope*(to.z-ramp.startZ)-radius*normalLength;
            if(a>0&&b>0)return false;
            if(a>0)enter=Math.Max(enter,a/(a-b));
            else if(b>0)exit=Math.Min(exit,a/(a-b));
            t=enter;return enter<=exit;
        }

        public static void Move(PlayerState p, V3 horizontal, float dt, bool jump)
        {
            if (jump && p.grounded) { p.verticalSpeed=8; p.grounded=false; }
            int steps=Math.Max(1,(int)Math.Ceiling(horizontal.Length/.18f));
            V3 step=horizontal/steps;
            for(int s=0;s<steps;s++)
            {
                V3 next=p.position+new V3(step.x,0,0);
                ResolveHorizontal(p,ref next); p.position=next;
                next=p.position+new V3(0,0,step.z);
                ResolveHorizontal(p,ref next); p.position=next;
            }
            float oldY=p.position.y;
            p.verticalSpeed-=22*dt;
            float newY=oldY+p.verticalSpeed*dt;
            float support=0;
            foreach(ArenaBox box in Boxes)
            {
                V3 a=box.Min,b=box.Max;
                bool overlap=p.position.x+PlayerRadius>a.x && p.position.x-PlayerRadius<b.x &&
                    p.position.z+PlayerRadius>a.z && p.position.z-PlayerRadius<b.z;
                if(!overlap) continue;
                if(oldY>=b.y-.02f && newY<=b.y) support=Math.Max(support,b.y);
                if(p.verticalSpeed>0 && oldY+PlayerHeight<=a.y && newY+PlayerHeight>=a.y)
                {newY=a.y-PlayerHeight;p.verticalSpeed=0;}
            }
            foreach(var ramp in Ramps)
            {
                if(!ramp.Contains(p.position.x,p.position.z))continue;
                float top=ramp.SurfaceHeight(p.position.z);
                if(oldY>=top-.02f&&newY<=top)support=Math.Max(support,top);
            }
            if(newY<=support) { newY=support; p.verticalSpeed=0; p.grounded=true; }
            else p.grounded=false;
            p.position.y=newY;
        }
        static void ResolveHorizontal(PlayerState p,ref V3 next)
        {
            foreach(var ramp in Ramps)
            {
                if(!ramp.Contains(next.x,next.z,PlayerRadius))continue;
                float top=ramp.SurfaceHeight(next.z);
                if(p.grounded&&Math.Abs(next.x-ramp.x)<=ramp.width*.5f&&Math.Abs(top-p.position.y)<=.15f)
                {next.y=top;continue;}
                if(next.y>=top-.02f)continue;
                if(Math.Abs(next.x-p.position.x)>.00001f)next.x=p.position.x;
                if(Math.Abs(next.z-p.position.z)>.00001f)next.z=p.position.z;
            }
            foreach(ArenaBox box in Boxes)
            {
                V3 a=box.Min,b=box.Max;
                if(next.y>=b.y-.01f || next.y+PlayerHeight<=a.y) continue;
                if(next.x+PlayerRadius<=a.x || next.x-PlayerRadius>=b.x || next.z+PlayerRadius<=a.z || next.z-PlayerRadius>=b.z) continue;
                // The capsule overlaps the platform before its feet reach the ramp's high edge.
                // Keep following the slope until the feet actually cross onto the platform.
                bool joinedRamp=false;
                if(box.platform)foreach(var ramp in Ramps)
                    if(ramp.Contains(next.x,next.z)&&Math.Abs(next.y-ramp.SurfaceHeight(next.z))<.02f&&
                        Math.Abs(ramp.height-b.y)<.01f&&(Math.Abs(ramp.endZ-a.z)<.01f||Math.Abs(ramp.endZ-b.z)<.01f))
                    {joinedRamp=true;break;}
                if(joinedRamp)continue;
                if(p.grounded && box.platform && b.y-p.position.y<=.65f)
                { next.y=b.y; continue; }
                if(Math.Abs(next.x-p.position.x)>.00001f) next.x=p.position.x;
                if(Math.Abs(next.z-p.position.z)>.00001f) next.z=p.position.z;
            }
        }
    }
}
