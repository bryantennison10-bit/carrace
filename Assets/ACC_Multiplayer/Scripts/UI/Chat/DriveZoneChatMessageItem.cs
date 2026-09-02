using UnityEngine;
using UnityEngine.UI;

public class DriveZoneChatMessageItem : MonoBehaviour
{
	[SerializeField] Text senderText;
	[SerializeField] Text messageText;
	[SerializeField] Text timeText;

	Text fallbackText;

	public void BindFallbackText (Text text)
	{
		fallbackText = text;
	}

	public void Set (DriveZoneChatMessage message)
	{
		if (fallbackText != null)
		{
			fallbackText.text = string.Format ("[{0:HH:mm}] {1}: {2}", message.Time, message.Sender, message.Text);
			return;
		}

		if (senderText != null)
		{
			senderText.text = message.Sender;
		}
		if (messageText != null)
		{
			messageText.text = message.Text;
		}
		if (timeText != null)
		{
			timeText.text = message.Time.ToString ("HH:mm");
		}
	}
}
