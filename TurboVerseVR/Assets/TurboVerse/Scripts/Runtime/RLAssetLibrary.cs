using UnityEngine;

namespace TurboVerse
{
    public sealed class RLAssetLibrary : ScriptableObject
    {
        public Texture2D Asphalt,Grass,Gravel,Rock,Deck,DeckEmission,Island;
        public Texture2D AsphaltNormal,GrassNormal,DeckNormal;
        public Material RealAsphalt,RealGrass,RealGravel,RealRock,SciFiDeck,SciFiIsland;
        public GameObject Pine,RockCluster,Pylon,Crystal,Tower;
    }
}
