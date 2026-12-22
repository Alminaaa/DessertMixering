using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the AspectRatioFitter ratio equal to the Image's sprite, also in edit mode.
/// With "Envelope Parent" the picture covers the whole screen without stretching.
/// With "Width Controls Height" the height follows the sprite shape.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Image))]
[RequireComponent(typeof(AspectRatioFitter))]
public class SpriteAspectFitter : MonoBehaviour
{
    private Image image;
    private AspectRatioFitter fitter;

    private void OnEnable()
    {
        Apply();
    }

    private void Update()
    {
        Apply();
    }

    private void Apply()
    {
        if (image == null)
            image = GetComponent<Image>();

        if (fitter == null)
            fitter = GetComponent<AspectRatioFitter>();

        if (image.sprite == null)
            return;

        Rect r = image.sprite.rect;

        if (r.height <= 0f)
            return;

        float aspect = r.width / r.height;

        if (!Mathf.Approximately(fitter.aspectRatio, aspect))
            fitter.aspectRatio = aspect;
    }
}
