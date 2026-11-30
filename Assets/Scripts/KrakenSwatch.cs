using UnityEngine;
using UnityEngine.UI;

// Shows the code-drawn Kraken King picture on the Kraken ship's shop card.
[RequireComponent(typeof(RawImage))]
public class KrakenSwatch : MonoBehaviour
{
    void Awake() => GetComponent<RawImage>().texture = KrakenShipVisual.CardTexture;
}
