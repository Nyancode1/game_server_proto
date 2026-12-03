using UnityEngine;

namespace DodgeballPrototype
{
    // Only the vertical pivot and obstruction distance lag behind the player. Mouse aim stays immediate.
    public sealed class SmoothCameraFollow
    {
        float height,verticalVelocity,distance,distanceVelocity;
        bool ready;
        public void Reset(){ready=false;verticalVelocity=distanceVelocity=0;}
        public Vector3 Track(Vector3 feet,bool grounded,float dt)
        {
            if(!ready){height=feet.y;ready=true;}
            height=Mathf.SmoothDamp(height,feet.y,ref verticalVelocity,grounded?.12f:.09f,30,dt);
            return new Vector3(feet.x,height+1.5f,feet.z);
        }
        public float ObstructionDistance(float allowed,float dt)
        {
            if(distance<=0||allowed<distance){distance=allowed;distanceVelocity=0;}
            else distance=Mathf.SmoothDamp(distance,allowed,ref distanceVelocity,.16f,40,dt);
            return distance;
        }
    }
}
