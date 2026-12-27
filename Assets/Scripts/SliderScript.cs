using UnityEngine;
using UnityEngine.UI;
using Photon.VR;

public class SliderScript : MonoBehaviour
{
    public Slider sliderRed;
    public Slider sliderGreen;
    public Slider sliderBlue;

    private void Start()
    {
        // Show the saved colour first, so untouched sliders don't overwrite it with black.
        Color saved = PhotonVRManager.GetColour();
        sliderRed.SetValueWithoutNotify(saved.r);
        sliderGreen.SetValueWithoutNotify(saved.g);
        sliderBlue.SetValueWithoutNotify(saved.b);

        sliderRed.onValueChanged.AddListener(Apply);
        sliderGreen.onValueChanged.AddListener(Apply);
        sliderBlue.onValueChanged.AddListener(Apply);
    }

    private void Apply(float _) =>
        PhotonVRManager.SetColour(new Color(sliderRed.value, sliderGreen.value, sliderBlue.value));
}
