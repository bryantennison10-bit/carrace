using UnityEngine;

public class AudioSourceGainFilter : MonoBehaviour
{
	public float LinearGain = 1f;

	void OnAudioFilterRead(float[] data, int channels)
	{
		if (Mathf.Approximately(LinearGain, 1f))
		{
			return;
		}

		for (int i = 0; i < data.Length; i++)
		{
			data[i] *= LinearGain;
		}
	}
}
