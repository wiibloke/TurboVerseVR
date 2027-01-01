using UnityEngine;

namespace TurboVerse
{
    internal static class RaceLegendsCockpitBuilder
    {
        // Slides the seat forward so the wheel is within reach, and lifts the instruments towards the line of sight.
        public static readonly Vector3 SeatForward=new Vector3(0,.052f,-.064f);

        public static Transform Build(Transform vehicle,Transform shell)
        {
            if(vehicle)shell.SetParent(vehicle,false);
            return CockpitInterior.Build(shell);
        }

        // The cabin belongs to the car, but it takes the seat's heading: the body's cosmetic slip and spin
        // would otherwise swing the dashboard around a driver whose view does not turn with it.
        public static void Seat(Transform shell,Transform seat,Vector3 eye)=>
            shell.SetPositionAndRotation(seat.TransformPoint(eye+SeatForward),seat.rotation);
    }
}
