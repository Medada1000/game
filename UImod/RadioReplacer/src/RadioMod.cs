using System;
using System.Collections.Generic;
using System.IO;
using MSCLoader;
using UnityEngine;

namespace RadioReplacer
{
    public class RadioMod : Mod
    {
        public override string ID => "RadioReplacer";
        public override string Name => "Radio Replacer (MWC)";
        public override string Author => "Admin";
        public override string Version => "1.0";
        public override Game SupportedGames => Game.MyWinterCar;

        private List<AudioClip> _customClips = new List<AudioClip>();
        private AudioSource _radioSource;
        private int _currentIndex = 0;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.Update, OnUpdate);
        }

        private void OnLoad()
        {
            LoadCustomMusic();
            FindRadio();
        }

        private void LoadCustomMusic()
        {
            string path = Path.Combine(ModLoader.GetModAssetsFolder(this), "RadioReplace");
            if (!Directory.Exists(path)) return;

            string[] files = Directory.GetFiles(path, "*.ogg");
            foreach (string file in files)
            {
                WWW www = new WWW("file://" + file);
                while (!www.isDone) { }

                if (string.IsNullOrEmpty(www.error))
                {
                    AudioClip clip = www.GetAudioClip(false, true);
                    if (clip != null)
                    {
                        clip.name = Path.GetFileName(file);
                        _customClips.Add(clip);
                        ModConsole.Print("[RadioReplacer] Загружен: " + clip.name);
                    }
                }
                else
                {
                    ModConsole.Error("[RadioReplacer] Ошибка: " + www.error);
                }
            }
        }

        private void FindRadio()
        {
            GameObject radio = GameObject.Find("Radio");
            if (radio != null)
                _radioSource = radio.GetComponent<AudioSource>();
        }

        private void OnUpdate()
        {
            if (_radioSource == null || _customClips.Count == 0) return;
            if (!_radioSource.isPlaying) PlayNext();
        }

        private void PlayNext()
        {
            _currentIndex = (_currentIndex + 1) % _customClips.Count;
            _radioSource.clip = _customClips[_currentIndex];
            _radioSource.Play();
        }
    }
}
