using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace VRCRain
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class VRCRainPresetPedestal : UdonSharpBehaviour
    {
        public VRCRainWeatherController weatherController;
        [Tooltip("0=Clear, 1=LightRain, 2=HeavyRain, 3=Storm, 4=ToggleRoofOcclusion, 5=CycleQualityTier, 6=TriggerLightning")]
        public int presetActionIndex = 2;

        public override void Interact()
        {
            if (weatherController == null) return;

            if (presetActionIndex == 0)
            {
                weatherController.ApplyPresetClear();
            }
            else if (presetActionIndex == 1)
            {
                weatherController.ApplyPresetLightRain();
            }
            else if (presetActionIndex == 2)
            {
                weatherController.ApplyPresetHeavyRain();
            }
            else if (presetActionIndex == 3)
            {
                weatherController.ApplyPresetStorm();
            }
            else if (presetActionIndex == 4)
            {
                weatherController.ToggleRoofOcclusion();
            }
            else if (presetActionIndex == 5)
            {
                weatherController.CycleQualityTier();
            }
            else if (presetActionIndex == 6)
            {
                weatherController.TriggerLightningNow();
            }
        }
    }
}
