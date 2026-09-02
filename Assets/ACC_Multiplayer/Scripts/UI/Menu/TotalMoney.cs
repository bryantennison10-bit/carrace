using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class TotalMoney : MonoBehaviour {

	[SerializeField] TextMeshProUGUI TotalMoneyText;

	void Awake ()
	{
		PlayerProfile.OnMoneyChanged += SetMoney;
		SetMoney (PlayerProfile.Money);
	}

	void OnDestroy ()
	{
		PlayerProfile.OnMoneyChanged -= SetMoney;
	}

	void SetMoney (int money)
	{
		TotalMoneyText.text = money.ToString();
	}
}
