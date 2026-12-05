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
        public const float PlayerRadius = .42f, PlayerHeight = 1.8f, BallRadius = .35f, HalfSize=24f;
        // Feet may climb this much without jumping. Anything taller is a wall for walking.
        public const float StepHeight = .5f;
        // Arena v4 (ArtSource/MapDesign/arena-v4-measured.png), built from the movement numbers:
        //   walk 8 m/s, roll 6.4 m, jump apex 1.39 m -> a jump lands on tops up to 1.85 m.
        //   Half walls are 1.4 m: above the lock-on line (hand 1.35 m -> chest 1.05 m) yet jumpable.
        //   High ground is 2.4 m: out of jump reach, so only the ramps lead up. Walls are 2.6 m+.
        // Mirror-symmetric north/south, so both teams get the same map. West = container yard
        // (short sightlines), east = open fountain plaza (long sightlines), centre = raised bridge.
        // Box names pick the Blender kit model the client draws (ArenaView.Kit).
        // platform=true: people stand on it and a ball may rest on it; false: a ball rolls off.
        static ArenaBox B(string name,float x,float z,float sx,float sz,float h,bool platform)
        {return new ArenaBox(name,new V3(x,h*.5f,z),new V3(sx,h,sz),platform);}
        public static readonly ArenaBox[] Boxes = {
            new ArenaBox("North boundary", new V3(0, 2, HalfSize), new V3(HalfSize*2+1, 4, 1)),
            new ArenaBox("South boundary", new V3(0, 2, -HalfSize), new V3(HalfSize*2+1, 4, 1)),
            new ArenaBox("West boundary", new V3(-HalfSize, 2, 0), new V3(1, 4, HalfSize*2-1)),
            new ArenaBox("East boundary", new V3(HalfSize, 2, 0), new V3(1, 4, HalfSize*2-1)),
            // Team bases: spawn on a 0.9 m balcony, one walkable step down, half walls in front.
            B("South base balcony",0,-21.5f,12,4,.9f,true),   B("North base balcony",0,21.5f,12,4,.9f,true),
            B("South base step",0,-18.75f,4,1.5f,.45f,true),  B("North base step",0,18.75f,4,1.5f,.45f,true),
            B("South base half wall W",-6,-16.5f,4,1,1.4f,true), B("South base half wall E",6,-16.5f,4,1,1.4f,true),
            B("North base half wall W",-6,16.5f,4,1,1.4f,true),  B("North base half wall E",6,16.5f,4,1,1.4f,true),
            B("South base side wall W",-14,-19,1,5,2.6f,false), B("South base side wall E",14,-19,1,5,2.6f,false),
            B("North base side wall W",-14,19,1,5,2.6f,false),  B("North base side wall E",14,19,1,5,2.6f,false),
            // Centre: an 18 m bridge (2.4 m) you cannot walk under; ramps face each team.
            B("Center bridge",0,0,18,4,2.4f,true),
            B("South mid half wall W",-5,-7,3,1,1.4f,true), B("South mid half wall E",5,-7,3,1,1.4f,true),
            B("North mid half wall W",-5,7,3,1,1.4f,true),  B("North mid half wall E",5,7,3,1,1.4f,true),
            // West: container yard. 2.6 m containers make alleys (narrowest 1.8 m); crates block lock-on.
            B("South container A",-18.5f,-6,6,2.4f,2.6f,false),  B("North container A",-18.5f,6,6,2.4f,2.6f,false),
            B("South container B",-12.5f,-10.5f,2.4f,6,2.6f,false), B("North container B",-12.5f,10.5f,2.4f,6,2.6f,false),
            B("South container C",-18.5f,-12.5f,6,2.4f,2.6f,false), B("North container C",-18.5f,12.5f,6,2.4f,2.6f,false),
            B("South crate",-18.5f,-9.25f,1.4f,1.4f,1.4f,true), B("North crate",-18.5f,9.25f,1.4f,1.4f,1.4f,true),
            B("Yard crate step low",-11,0,2,2.4f,.45f,true), B("Yard crate step high",-13,0,2,2.4f,.9f,true),
            B("Yard lookout deck",-17,0,6,4,1.35f,true),
            // East: open fountain plaza. The 1 m rim does not stop lock-on; the 3 m statue does.
            B("Fountain rim S",17,-3,6,.8f,1,true), B("Fountain rim N",17,3,6,.8f,1,true),
            B("Fountain rim W",14.4f,0,.8f,5.2f,1,true), B("Fountain rim E",19.6f,0,.8f,5.2f,1,true),
            B("Fountain statue",17,0,1.4f,1.4f,3,false),
            B("South lamp post",13,-10,.8f,.8f,4,false), B("North lamp post",13,10,.8f,.8f,4,false),
            B("South bench",20,-11.5f,3,1,.45f,true), B("North bench",20,11.5f,3,1,.45f,true)
        };
        public static readonly ArenaRamp[] Ramps = {
            new ArenaRamp("South bridge ramp",0,-9,-2,4,2.4f),
            new ArenaRamp("North bridge ramp",0,9,2,4,2.4f)
        };
        public static readonly V3[] BallSpawns = {
            new V3(0,2.4f+BallRadius+.05f,.6f), new V3(-17,1.35f+BallRadius+.05f,.8f), new V3(21.5f,BallRadius+.05f,0),
            new V3(-20.5f,BallRadius+.05f,-9.25f), new V3(-20.5f,BallRadius+.05f,9.25f),
            new V3(12,BallRadius+.05f,-5), new V3(12,BallRadius+.05f,5)
        };
        // Each team starts on its own balcony (0.9 m), facing the centre.
        public static V3 Spawn(int id) { return new V3(0, .9f, id == 1 ? -21.5f : 21.5f); }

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
        // Same sweep as HitWall, plus the outward normal of the surface that was hit first.
        public static bool HitWall(V3 from, V3 to, float radius, out float nearest, out V3 normal)
        {
            nearest=1;bool hit=false;normal=new V3(0,1,0);V3 e=new V3(radius,radius,radius),d=to-from;
            foreach(ArenaBox box in Boxes)
                if(SegmentBox(from,to,box.Min-e,box.Max+e,out float t)&&t<=nearest)
                {nearest=t;hit=true;normal=BoxNormal(from+d*t,box.Min-e,box.Max+e,d);}
            foreach(var ramp in Ramps)
                if(SegmentRamp(from,to,ramp,radius,out float t)&&t<=nearest)
                {
                    nearest=t;hit=true;V3 p=from+d*t;float half=ramp.width*.5f+radius;
                    float surface=ramp.Slope*(p.z-ramp.startZ)+radius*(float)Math.Sqrt(1+ramp.Slope*ramp.Slope);
                    if(p.y>=surface-.05f)normal=new V3(0,1,-ramp.Slope).Normalized;
                    else if(Math.Abs(p.x-ramp.x)>=half-.05f)normal=new V3(Math.Sign(p.x-ramp.x),0,0);
                    else normal=new V3(0,0,Math.Sign(ramp.endZ-ramp.startZ));   // the tall back face
                }
            if (to.y < radius && from.y >= radius)
            { float t=(from.y-radius)/(from.y-to.y); if(t<=nearest) {nearest=t;hit=true;normal=new V3(0,1,0);} }
            return hit;
        }
        // The face of an (expanded) box a point on its surface sits on: the axis it is closest to leaving by.
        static V3 BoxNormal(V3 p,V3 min,V3 max,V3 travel)
        {
            float[] gaps={p.x-min.x,max.x-p.x,p.y-min.y,max.y-p.y,p.z-min.z,max.z-p.z};
            V3[] normals={new V3(-1,0,0),new V3(1,0,0),new V3(0,-1,0),new V3(0,1,0),new V3(0,0,-1),new V3(0,0,1)};
            int best=-1;
            for(int i=0;i<6;i++)
                if(V3.Dot(normals[i],travel)<0&&(best<0||gaps[i]<gaps[best]))best=i;   // only faces the ball moved into
            return best<0?new V3(0,1,0):normals[best];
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

        // Player movement = circle (radius PlayerRadius) on the XZ plane + feet height.
        // An obstacle is solid only if its top is more than StepHeight above the feet.
        // Solids PUSH the circle out along the shortest direction (slide), instead of
        // cancelling the move. The old "cancel the move" rule froze a player who ended a
        // frame overlapping a ramp side: every direction, including "away", was cancelled.
        // Returns the total horizontal push the walls applied (zero when nothing was touched): its direction is the wall normal.
        public static V3 Move(PlayerState p, V3 horizontal, float dt, bool jump)
        {
            if (jump && p.grounded) { p.verticalSpeed=8; p.grounded=false; }
            int steps=Math.Max(1,(int)Math.Ceiling(horizontal.Length/.18f));
            V3 step=horizontal/steps;
            V3 pos=p.position;
            V3 pushed=new V3();
            if(steps==1&&horizontal.Length<.00001f)PushOut(ref pos);   // standing still still escapes overlaps
            else for(int s=0;s<steps;s++){V3 free=pos+step;pos=free;PushOut(ref pos);pushed=pushed+(pos-free);}
            p.position.x=pos.x;p.position.z=pos.z;

            float oldY=p.position.y;
            float ground=GroundUnder(p.position.x,p.position.z,oldY);
            float newY;
            if(p.grounded&&p.verticalSpeed<=0&&ground>=oldY-StepHeight&&ground<=oldY+StepHeight)
            { newY=ground; p.verticalSpeed=0; p.grounded=true; }          // walk along slopes and steps
            else
            {
                p.verticalSpeed-=22*dt;
                newY=oldY+p.verticalSpeed*dt;
                if(p.verticalSpeed<=0&&newY<=ground){ newY=ground; p.verticalSpeed=0; p.grounded=true; }
                else p.grounded=false;
            }
            p.position.y=newY;
            pushed.y=0;return pushed;
        }
        // Highest walkable surface under the player's centre that the feet can reach.
        public static float GroundUnder(float x,float z,float feet)
        {
            float best=0;
            foreach(ArenaBox box in Boxes)
            {
                V3 a=box.Min,b=box.Max;
                if(x<a.x||x>b.x||z<a.z||z>b.z||b.y>feet+StepHeight)continue;
                best=Math.Max(best,b.y);
            }
            foreach(var ramp in Ramps)
            {
                if(!ramp.Contains(x,z))continue;
                float top=ramp.SurfaceHeight(z);
                if(top<=feet+StepHeight)best=Math.Max(best,top);
            }
            return best;
        }
        static void PushOut(ref V3 pos)
        {
            // Two passes settle corners where two solids meet.
            for(int pass=0;pass<2;pass++)
            {
                foreach(ArenaBox box in Boxes)
                {
                    V3 a=box.Min,b=box.Max;
                    if(b.y<=pos.y+StepHeight||a.y>=pos.y+PlayerHeight)continue;
                    PushCircleOutOfRect(ref pos,a.x,b.x,a.z,b.z);
                }
                foreach(var ramp in Ramps)
                {
                    float half=ramp.width*.5f;
                    if(pos.y+StepHeight>=ramp.height)continue;
                    // Only the part of the wedge taller than a step blocks, so the low end stays open.
                    float blockStart=ramp.startZ+(ramp.endZ-ramp.startZ)*V3.Clamp((pos.y+StepHeight)/ramp.height,0,1);
                    float bMin=Math.Min(blockStart,ramp.endZ),bMax=Math.Max(blockStart,ramp.endZ);
                    PushCircleOutOfRect(ref pos,ramp.x-half,ramp.x+half,bMin,bMax);
                }
            }
        }
        static void PushCircleOutOfRect(ref V3 pos,float minX,float maxX,float minZ,float maxZ)
        {
            float cx=V3.Clamp(pos.x,minX,maxX),cz=V3.Clamp(pos.z,minZ,maxZ);
            float dx=pos.x-cx,dz=pos.z-cz,d2=dx*dx+dz*dz;
            if(d2>=PlayerRadius*PlayerRadius)return;
            if(d2>.0000001f)
            {
                float d=(float)Math.Sqrt(d2),push=PlayerRadius-d;
                pos.x+=dx/d*push;pos.z+=dz/d*push;
                return;
            }
            // Centre is inside the rectangle: leave by the nearest face.
            float left=pos.x-minX,right=maxX-pos.x,down=pos.z-minZ,up=maxZ-pos.z;
            float m=Math.Min(Math.Min(left,right),Math.Min(down,up));
            if(m==left)pos.x=minX-PlayerRadius;else if(m==right)pos.x=maxX+PlayerRadius;
            else if(m==down)pos.z=minZ-PlayerRadius;else pos.z=maxZ+PlayerRadius;
        }

        // Where a dropped ball comes to rest under (x,z), at or below height y.
        // restable=false means the surface is the top of a wall nobody can stand on.
        public static float BallFloor(float x,float z,float y,out bool restable,out ArenaBox top)
        {
            float floor=BallRadius;restable=true;top=default(ArenaBox);
            foreach(var box in Boxes)
            {
                V3 a=box.Min,b=box.Max;
                if(x<a.x-.05f||x>b.x+.05f||z<a.z-.05f||z>b.z+.05f)continue;
                float level=b.y+BallRadius;
                if(y>=level-.04f&&level>floor){floor=level;restable=box.platform;top=box;}
            }
            foreach(var ramp in Ramps)
            {
                if(!ramp.Contains(x,z))continue;
                float level=ramp.SurfaceHeight(z)+BallRadius*(float)Math.Sqrt(1+ramp.Slope*ramp.Slope);
                if(y>=level-.04f&&level>floor){floor=level;restable=true;}
            }
            return floor;
        }
    }
}
