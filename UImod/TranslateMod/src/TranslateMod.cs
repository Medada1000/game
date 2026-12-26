using System;
using System.Collections.Generic;
using System.IO;
using MSCLoader;
using UnityEngine;
using UnityEngine.UI;

[assembly: AssemblyTitle("TranslateMod")]
[assembly: AssemblyDescription("Russian translation - AI-generated code")]
[assembly: AssemblyTrademark("AI-generated code")]

namespace TranslateMod
{
    public class TranslateMod : Mod
    {
        public override string ID { get { return "TranslateMod"; } }
        public override string Name { get { return "Russian Translate"; } }
        public override string Author { get { return "Admin"; } }
        public override string Version { get { return "1.2"; } }
        public override Game SupportedGames { get { return Game.MyWinterCar; } }
        public override string Description { get { return "Русский перевод интерфейса, подсказок и субтитров."; } }

        private readonly Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Font _font;
        private Material _fontMaterial;
        private float _nextScan;
        private bool _fontReady;

        public override void ModSetup()
        {
            SetupFunction(Setup.OnMenuLoad, OnMenuLoad);
            SetupFunction(Setup.OnLoad, OnGameLoad);
            SetupFunction(Setup.Update, OnUpdate);
        }

        private void OnMenuLoad() { PrepareFont(); LoadUserFile(); BuildDictionary(); ApplyAll(); }
        private void OnGameLoad() { PrepareFont(); LoadUserFile(); BuildDictionary(); ApplyAll(); }

        private void OnUpdate()
        {
            // подсказки/субтитры появляются динамически — сканируем периодически
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.25f;
                ApplyAll();
            }
        }

        // ================== СЛОВАРЬ ==================
        private void LoadUserFile()
        {
            try
            {
                string dir = Path.Combine(ModLoader.GetModAssetsFolder(this), "Translate");
                string file = Path.Combine(dir, "ru.txt");
                if (!File.Exists(file)) return;

                foreach (string line in File.ReadAllLines(file))
                {
                    string l = line.Trim();
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    int eq = l.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = l.Substring(0, eq).Trim();
                    string v = l.Substring(eq + 1).Trim();
                    if (k.Length > 0 && v.Length > 0) _map[k] = v;
                }
            }
            catch (Exception e)
            {
                ModConsole.Error("[TranslateMod] ru.txt: " + e.Message);
            }
        }

        private void BuildDictionary()
        {
            // ---- HUD: статистика ----
            _map["HUNGER"] = "ГОЛОД";
            _map["THIRST"] = "ЖАЖДА";
            _map["THrist"] = "ЖАЖДА";
            _map["FATIGUE"] = "УСТАЛОСТЬ";
            _map["STRESS"] = "СТРЕСС";
            _map["URINE"] = "НУЖДА";
            _map["DIRTINESS"] = "ГРЯЗНОСТЬ";
            _map["MONEY"] = "ДЕНЬГИ";
            _map["MORTAL"] = "ЗДОРОВЬЕ";
            _map["DAY"] = "ДЕНЬ";
            _map["JAILTIME"] = "СРОК";
            _map["BODYTEMP"] = "ТЕМП. ТЕЛА";
            _map["SWEAT"] = "ПОТ";
            _map["TEMP"] = "ТЕМПЕРАТУРА";
            _map["MONDAY"] = "ПОНЕДЕЛЬНИК";
            _map["TUESDAY"] = "ВТОРНИК";
            _map["WEDNESDAY"] = "СРЕДА";
            _map["THURSDAY"] = "ЧЕТВЕРГ";
            _map["FRIDAY"] = "ПЯТНИЦА";
            _map["SATURDAY"] = "СУББОТА";
            _map["SUNDAY"] = "ВОСКРЕСЕНЬЕ";

            // ---- Подсказки ----
            _map["PICK UP"] = "ВЗЯТЬ";
            _map["DROP"] = "БРОСИТЬ";
            _map["USE"] = "ИСПОЛЬЗОВАТЬ";
            _map["DRIVE"] = "ЕХАТЬ";
            _map["GET IN"] = "СЕСТЬ";
            _map["GET OUT"] = "ВЫЙТИ";
            _map["OPEN"] = "ОТКРЫТЬ";
            _map["CLOSE"] = "ЗАКРЫТЬ";
            _map["OPEN DOOR"] = "ОТКРЫТЬ ДВЕРЬ";
            _map["CLOSE DOOR"] = "ЗАКРЫТЬ ДВЕРЬ";
            _map["PULL"] = "ТЯНУТЬ";
            _map["PUSH"] = "ТОЛКАТЬ";
            _map["TURN ON"] = "ВКЛЮЧИТЬ";
            _map["TURN OFF"] = "ВЫКЛЮЧИТЬ";
            _map["BUY"] = "КУПИТЬ";
            _map["SELL"] = "ПРОДАТЬ";
            _map["TALK"] = "ГОВОРИТЬ";
            _map["SIT"] = "СЕСТЬ";
            _map["SLEEP"] = "СПАТЬ";
            _map["DRINK"] = "ПИТЬ";
            _map["EAT"] = "ЕСТЬ";
            _map["FILL"] = "ЗАЛИТЬ";
            _map["REPAIR"] = "ПОЧИНИТЬ";
            _map["INSTALL"] = "УСТАНОВИТЬ";
            _map["REMOVE"] = "СНЯТЬ";
            _map["PART NAME"] = "НАЗВАНИЕ ДЕТАЛИ";
            _map["INTERACTION"] = "ВЗАИМОДЕЙСТВИЕ";

            // ---- Меню ----
            _map["NEW GAME"] = "НОВАЯ ИГРА";
            _map["CONTINUE"] = "ПРОДОЛЖИТЬ";
            _map["OPTIONS"] = "НАСТРОЙКИ";
            _map["SETTINGS"] = "НАСТРОЙКИ";
            _map["CONTROLS"] = "УПРАВЛЕНИЕ";
            _map["CREDITS"] = "РАЗРАБОТЧИКИ";
            _map["QUIT"] = "ВЫХОД";
            _map["EXIT"] = "ВЫХОД";
            _map["RESUME"] = "ПРОДОЛЖИТЬ";
            _map["PAUSED"] = "ПАУЗА";
            _map["GRAPHICS"] = "ГРАФИКА";
            _map["AUDIO"] = "ЗВУК";
            _map["QUALITY"] = "КАЧЕСТВО";
            _map["RESOLUTION"] = "РАЗРЕШЕНИЕ";
            _map["FULLSCREEN"] = "ПОЛНЫЙ ЭКРАН";
            _map["VOLUME"] = "ГРОМКОСТЬ";
            _map["MUSIC"] = "МУЗЫКА";
            _map["SENSITIVITY"] = "ЧУВСТВИТЕЛЬНОСТЬ";
            _map["APPLY"] = "ПРИМЕНИТЬ";
            _map["BACK"] = "НАЗАД";
            _map["CANCEL"] = "ОТМЕНА";
            _map["YES"] = "ДА";
            _map["NO"] = "НЕТ";
        }

        // ================== ПРИМЕНЕНИЕ ==================
        private void ApplyAll()
        {
            if (!_fontReady || _map.Count == 0) return;

            TextMesh[] meshes = Resources.FindObjectsOfTypeAll<TextMesh>();
            for (int i = 0; i < meshes.Length; i++)
            {
                TextMesh tm = meshes[i];
                if (tm == null || string.IsNullOrEmpty(tm.text)) continue;

                string tr;
                if (_map.TryGetValue(tm.text.Trim(), out tr)) tm.text = tr;

                // кириллица: шрифт + материал рендерера (иначе будут квадраты)
                if (_font != null && tm.font != _font)
                {
                    tm.font = _font;
                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        Material m = new Material(_fontMaterial);
                        m.hideFlags = HideFlags.HideAndDontSave;
                        mr.material = m;
                    }
                }
            }

            Text[] texts = Resources.FindObjectsOfTypeAll<Text>();
            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t == null || string.IsNullOrEmpty(t.text)) continue;

                string tr;
                if (_map.TryGetValue(t.text.Trim(), out tr)) t.text = tr;

                if (_font != null && t.font != _font) t.font = _font;
            }
        }
    }
}

        private void PrepareFont()
        {
            if (_fontReady) return;

            string[] candidates = { "Segoe UI", "Arial", "Tahoma", "Verdana" };
            foreach (string name in candidates)
            {
                Font f = Font.CreateDynamicFontFromOSFont(name, 16);
                if (f != null)
                {
                    if (f.HasCharacter('Я') && f.HasCharacter('Ж') && f.HasCharacter('ё'))
                    {
                        _font = f;
                        break;
                    }
                    if (_font == null) _font = f;
                }
            }

            if (_font != null)
            {
                _fontMaterial = new Material(Shader.Find("GUI/Text Shader"));
                _fontMaterial.hideFlags = HideFlags.HideAndDontSave;
                _fontMaterial.mainTexture = _font.material.mainTexture;
                _fontReady = true;
                ModConsole.Print("[TranslateMod] Шрифт: " + _font.name);
            }
            else
            {
                ModConsole.Error("[TranslateMod] Не найден системный шрифт с кириллицей!");
            }
        }
    }
}
