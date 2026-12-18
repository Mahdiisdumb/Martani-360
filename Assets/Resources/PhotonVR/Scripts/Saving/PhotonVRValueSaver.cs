using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Photon.VR.Saving
{
    public class PhotonVRValueSaver : MonoBehaviour
    {
        public static void SaveDictionary(string location, Dictionary<string, string> value)
        {
            if (value == null) return;
            PlayerPrefs.SetString(location, string.Join(",", value.Keys));
            foreach (KeyValuePair<string, string> kv in value)
            {
                if (!string.IsNullOrEmpty(kv.Key))
                    PlayerPrefs.SetString(location + kv.Key, kv.Value ?? string.Empty);
            }
        }

        public static Dictionary<string, string> GetDictionary(string location)
        {
            Dictionary<string, string> value = new Dictionary<string, string>();
            string raw = PlayerPrefs.GetString(location, string.Empty);
            if (string.IsNullOrEmpty(raw)) return value;

            string[] locations = raw.Split(',');
            foreach (string str in locations)
            {
                if (!string.IsNullOrEmpty(str))
                    value[str] = PlayerPrefs.GetString(location + str, string.Empty);
            }
            return value;
        }
    }
}
