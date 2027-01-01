using UnityEngine;

namespace TurboVerse
{
    internal sealed class RaceLegendsCockpitTelemetry
    {
        public Transform SteeringWheel;
        public float SpeedMph,RpmNormalised,BoostNormalised,SteeringInput;
        public int Gear=1;
        public float MaxWheelAngle=70f;

        public void SetTelemetry(float speed,int gear,float rpm,float boost,float steering)
        {
            SpeedMph=speed;Gear=gear;RpmNormalised=Mathf.Clamp01(rpm);BoostNormalised=Mathf.Clamp01(boost);
            SteeringInput=Mathf.Clamp(steering,-1,1);
        }

        public void Apply()
        {
            if(SteeringWheel)SteeringWheel.localRotation=Quaternion.Euler(0,0,-SteeringInput*MaxWheelAngle);
        }
    }
}
