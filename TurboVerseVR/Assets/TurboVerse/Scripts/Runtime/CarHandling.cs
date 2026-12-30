using UnityEngine;

namespace TurboVerse
{
    // Presentation only: RaceSimulation stays authoritative for position, collisions and scoring.
    // These springs decide how the Open Road GT shows that motion: it points along the direction it is
    // actually travelling (no crabbing), the body rolls and pitches on its suspension while the wheels
    // stay planted, and the chase camera trails the car sideways instead of snapping with it.
    internal sealed class CarHandling
    {
        public const float MaxSlip=.42f,RealRoll=3.2f,SciFiBank=10f,CameraLag=.16f;
        public float Yaw=>yaw;
        public float Roll=>roll;
        public float Pitch=>pitch;
        public float Steer {get;private set;}
        public float Bob {get;private set;}
        public float Speed {get;private set;}
        public float CameraX {get;private set;}
        private float yaw,roll,pitch,yawRate,rollRate,pitchRate,time=-1,distance,lateral,drift;

        public void Update(RaceSimulation race,float heading,bool sciFi,float cameraTarget)
        {
            var dt=race.VisualTime-time;
            var snap=time<0||dt<0||dt>.25f;
            time=race.VisualTime;
            var currentDistance=race.OnEntryLane?race.Entry.Start+race.EntryDistance:race.Distance;
            var currentLateral=race.OnEntryLane?race.Entry.Centre+race.EntryOffset:race.Lateral;
            var moved=currentDistance-distance;
            var slid=currentLateral-lateral;
            distance=currentDistance;
            lateral=currentLateral;
            var previous=Speed;
            if(snap)
            {
                Speed=race.OnEntryLane?race.EntrySpeed:Mathf.Min(race.Speed,25)*race.Drive*.5525f;
                drift=race.SteeringVelocity+race.Cornering;
            }
            else if(dt>0)
            {
                var blend=1-Mathf.Exp(-dt/.12f);
                Speed=Mathf.Lerp(Speed,race.OnEntryLane?race.EntrySpeed:Mathf.Max(0,moved/dt),blend);
                drift=Mathf.Lerp(drift,slid/dt,blend);
            }
            var accel=snap||dt<=0?0:(Speed-previous)/dt;

            var steerInput=race.SteeringVelocity/RaceSimulation.SteerLimit(race.SpeedFraction);
            var guidance=race.IsDemo?1:RaceSimulation.SteeringHelp(race.SteeringAssist);
            var load=Mathf.Clamp(steerInput*.8f+Mathf.Clamp(heading*2,-.7f,.7f)*guidance,-1.3f,1.3f);
            // Mostly the measured sideways motion, plus some steering intent so pushing against the barrier still shows.
            var slip=Mathf.Clamp(Mathf.Atan2(Mathf.Lerp(drift,race.SteeringVelocity+race.Cornering,.3f),Mathf.Max(Speed,12)),-MaxSlip,MaxSlip);
            var yawTarget=Mathf.Clamp(heading*2f*guidance+slip+steerInput*.35f,-.55f,.55f);
            var rollTarget=(sciFi?-SciFiBank:RealRoll)*load;
            var pitchTarget=Mathf.Clamp(-accel*.15f,-1.6f,2.2f);
            var steerTarget=Mathf.Clamp(steerInput*20+heading*Mathf.Rad2Deg*1.2f*guidance,-28,28);
            Bob=(Mathf.Sin(race.Distance*1.9f)*.004f+Mathf.Sin(race.Distance*.53f+1)*.006f)*Mathf.Clamp01(Speed/40);
            if(snap)
            {
                yaw=yawTarget;roll=rollTarget;pitch=0;Steer=steerTarget;CameraX=cameraTarget;
                yawRate=rollRate=pitchRate=0;
                return;
            }
            if(dt<=0)return;
            Steer=Mathf.Lerp(Steer,steerTarget,1-Mathf.Exp(-dt/.06f));
            CameraX=Mathf.Lerp(CameraX,cameraTarget,1-Mathf.Exp(-dt/CameraLag));
            for(var left=dt;left>0;left-=1/120f)
            {
                var step=Mathf.Min(left,1/120f);
                Spring(ref yaw,ref yawRate,yawTarget,12,.85f,step);
                Spring(ref roll,ref rollRate,rollTarget,8,.45f,step);
                Spring(ref pitch,ref pitchRate,pitchTarget,7,.4f,step);
            }
        }

        private static void Spring(ref float value,ref float rate,float target,float omega,float damping,float dt)
        {
            rate+=(omega*omega*(target-value)-2*damping*omega*rate)*dt;
            value+=rate*dt;
        }
    }
}
