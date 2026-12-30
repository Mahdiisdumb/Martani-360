using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine.SceneManagement;
public class MainMenuHandler : MonoBehaviour
{
    public GameObject GameCanvas;
    public GameObject SelectionCanvas;
    public TextMeshProUGUI Title;
    public TextMeshProUGUI Desc;
    public Image LoadIconHere;
    public Button Goto;
    public int GlobalSceneInt;
    [Serializable]
    public class GameModeArray
    {
        public Button Game;
        public Sprite ico;
        public string desc;
        public string name;
        public int index;
    }
    public List<GameModeArray> Games = new List<GameModeArray>();
    void Start()
    {
        foreach (GameModeArray game in Games)
        {
            game.Game.onClick.AddListener(() =>
            {
                SelectionCanvas.SetActive(false);
                GameCanvas.SetActive(true);
                Title.text = game.name;
                Desc.text = game.desc;
                LoadIconHere.sprite = game.ico;
                GlobalSceneInt = game.index;
            });   
        }
        Goto.onClick.AddListener(() => { SceneManager.LoadScene(GlobalSceneInt);});
    }
}