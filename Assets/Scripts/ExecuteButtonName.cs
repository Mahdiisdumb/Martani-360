using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.VR;
using PlayFab;
using PlayFab.ClientModels;

public class ExecuteButtonName : MonoBehaviour
{
    public NameScript nameScript;
    public string Handtag;

    private void OnTriggerEnter(Collider other)
    {
        if (other.transform.tag == Handtag)
        {
            string chosenName = nameScript != null && nameScript.NameVar.Length >= 1
                ? nameScript.NameVar
                : "steve" + Random.Range(0, 1000).ToString();

            PhotonVRManager.SetUsername(chosenName);
            PlayerPrefs.SetString("username", chosenName);

            if (PlayFabClientAPI.IsClientLoggedIn())
            {
                PlayFabClientAPI.UpdateUserTitleDisplayName(new UpdateUserTitleDisplayNameRequest
                {
                    DisplayName = PlayerPrefs.GetString("username")
                }, delegate (UpdateUserTitleDisplayNameResult result)
                {
                    Debug.Log("Display Name Changed!");
                }, delegate (PlayFabError error)
                {
                    Debug.Log("Error");
                    if (error.Error == PlayFabErrorCode.AccountBanned)
                    {
                        Application.Quit();
                    }
                });
            }
        }
    }
}
