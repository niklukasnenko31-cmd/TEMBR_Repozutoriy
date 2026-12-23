using System;
using System.Collections.Generic;
using System.Globalization;

namespace Tembr
{
    /// <summary>Налаштування одного голосу. Усі параметри — числа, щоб легко зберігати.</summary>
    class Voice
    {
        public string Name = "Новий голос";
        public bool Builtin;
        public string Cat = "Мої";        // категорія для фільтра
        public string Art = "";           // малюнок аватарки
        public float Pitch;        // висота, півтонів −12…+12
        public float Formant;      // тембр, півтонів −12…+12
        public float Robot;        // 0/1 роботизація
        public float Whisper;      // 0/1 шепіт
        public float Ring;         // кільцева модуляція, Гц (0 — вимк.)
        public float Distort;      // 0…1
        public float Chorus;       // 0…1
        public float Flanger;      // 0…1
        public float Tremolo;      // 0…1
        public float Echo;         // 0…1
        public float EchoMs = 280;
        public float EchoFb = 0.35f;
        public float Reverb;       // 0…1
        public float Room = 0.6f;  // розмір приміщення 0…1
        public float LowCut;       // Гц (0 — вимк.)
        public float HighCut;      // Гц (0 — вимк.)
        public float Bass;         // дБ −12…+12
        public float Treble;       // дБ −12…+12
        public float Hiss;         // шум рації 0…1
        public float Vibrato;      // коливання висоти, півтонів 0…2
        public float VibRate = 5.5f; // швидкість вібрато, Гц
        public float Tune;         // автотюн 0…1 (1 — чітко по нотах)
        public float Harmony;      // другий голос: інтервал у півтонах (0 — вимк.)
        public float HarmMix = 0.5f; // гучність другого голосу 0…1
        public float Crush;        // «8-біт» 0…1
        public float Wah;          // вау-фільтр 0…1
        public float Target;       // бажана висота голосу, Гц (0 — вимк.): працює однаково для будь-якого вхідного голосу
        public float Breath;       // «подих» у голосі 0…1 (жіночі й літні голоси)
        public float Clip;         // жорстке перевантаження 0…1: голос «рветься», як у гучномовці на межі
        public float Tone = 50;    // «Тон» як у Voicemod: 0…100, 50 — ваш голос; змінює висоту разом із «розміром» голосу

        /// <summary>Тон 0…100 → півтони: вниз до −16 (на півтори октави), вгору до +8.</summary>
        public static float ToneSemitones(float tone)
        {
            float t = Math.Max(0, Math.Min(100, tone)) - 50;
            return t < 0 ? t * 16f / 50f : t * 8f / 50f;
        }

        /// <summary>Підсумкова висота й тембр у півтонах з урахуванням «Тону».</summary>
        public float PitchTotal => Pitch + ToneSemitones(Tone);
        public float FormantTotal => Formant + ToneSemitones(Tone) * 0.6f;
        public bool Pro;           // голос доступний у Pro
        /// <summary>Які повзунки показати справа і як їх назвати: "Pitch:Глибина;Distort:Хрип" (порожньо — як зазвичай).</summary>
        public string Knobs = "";

        static readonly string[] Keys =
            { "Pitch", "Formant", "Robot", "Whisper", "Ring", "Distort", "Chorus", "Flanger", "Tremolo", "Echo", "EchoMs",
              "EchoFb", "Reverb", "Room", "LowCut", "HighCut", "Bass", "Treble", "Hiss",
              "Vibrato", "VibRate", "Tune", "Harmony", "HarmMix", "Crush", "Wah", "Target", "Breath", "Clip", "Tone" };

        public Voice Clone() { var v = (Voice)MemberwiseClone(); v.Builtin = false; return v; }

        public float Get(string k) => (float)typeof(Voice).GetField(k).GetValue(this);
        public void Set(string k, float v) => typeof(Voice).GetField(k).SetValue(this, v);

        public static string[] ParamKeys => Keys;

        /// <summary>Рядок коду для списку вбудованих голосів (для розробників).</summary>
        public string ToCode()
        {
            var def = new Voice();
            var parts = new List<string>();
            foreach (var k in Keys)
            {
                float v = Get(k);
                if (Math.Abs(v - def.Get(k)) < 1e-4f) continue;
                string s = v.ToString("0.###", CultureInfo.InvariantCulture);
                parts.Add("v." + k + " = " + s + (s.Contains(".") ? "f" : "") + ";");
            }
            if (Pro) parts.Add("v.Pro = true;");
            return "B(\"" + (Cat ?? "Мої") + "\", \"" + (Art ?? "") + "\", \"" + Name + "\", v => { " + string.Join(" ", parts) + (parts.Count > 0 ? " " : "") + "}),";
        }

        public string Serialize()
        {
            var parts = new List<string> { Name.Replace("|", "/").Replace("=", "-") };
            foreach (var k in Keys) parts.Add(k + "=" + Get(k).ToString(CultureInfo.InvariantCulture));
            return string.Join("|", parts);
        }

        public static Voice Parse(string line)
        {
            var parts = line.Split('|');
            var v = new Voice { Name = parts[0] };
            for (int i = 1; i < parts.Length; i++)
            {
                int e = parts[i].IndexOf('=');
                if (e < 0) continue;
                float f;
                string k = parts[i].Substring(0, e);
                if (Array.IndexOf(Keys, k) >= 0 && float.TryParse(parts[i].Substring(e + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                    v.Set(k, f);
            }
            return v;
        }

        static Voice B(string cat, string art, string name, Action<Voice> set)
        {
            var v = new Voice { Name = name, Builtin = true, Cat = cat, Art = art };
            set(v);
            return v;
        }

        /// <summary>Вбудований Pro-голос.</summary>
        static Voice P(string cat, string art, string name, Action<Voice> set)
        {
            var v = B(cat, art, name, set);
            v.Pro = true;
            return v;
        }

        /// <summary>Найпопулярніші голоси — завжди на початку, саме в такому порядку.</summary>
        public static readonly string[] Popular =
            { "Чистий мікрофон", "Глибокий тон", "Монстр", "Бурундук", "Собор", "Печера", "Мегафон", "Рація", "Диктор", "Вокзал" };

        /// <summary>Вбудовані голоси: спершу популярні, далі безкоштовні, потім Pro.</summary>
        public static List<Voice> Ordered()
        {
            var all = BuiltIns();
            var list = new List<Voice>();
            foreach (var n in Popular) { var v = all.Find(x => x.Name == n); if (v != null) list.Add(v); }
            foreach (var v in all) if (!list.Contains(v) && !v.Pro) list.Add(v);
            foreach (var v in all) if (!list.Contains(v)) list.Add(v);
            return list;
        }

        public bool IsPopular => Builtin && Array.IndexOf(Popular, Name) >= 0;

        public static readonly string[] Categories = { "Усі", "Популярні", "Улюблені", "Pro", "Люди", "Глибокі", "Високі", "Роботи", "Жахи", "Техніка", "Простір", "Музика", "Фан", "Мої" };

        /// <summary>Сирі голоси, які бачать лише розробники й тестери (категорія «Експерименти»).</summary>
        public static List<Voice> Experimental() => new List<Voice>
        {
            B("Експерименти", "lab", "Нейро-диктор", v => { v.Pitch = -1; v.Formant = 2; v.Chorus = 0.25f; v.Reverb = 0.1f; v.Treble = 3; }),
            B("Експерименти", "lab", "Інверсія", v => { v.Pitch = -6; v.Formant = 5; }),
            B("Експерименти", "lab", "Радіо 1950", v => { v.LowCut = 450; v.HighCut = 3400; v.Hiss = 0.35f; v.Distort = 0.2f; v.Reverb = 0.08f; }),
            B("Експерименти", "lab", "Луна в горах", v => { v.Echo = 0.55f; v.EchoMs = 380; v.EchoFb = 0.55f; v.Reverb = 0.2f; v.Room = 0.9f; }),
            B("Експерименти", "lab", "Залізний робот", v => { v.Robot = 1; v.Ring = 30; v.Distort = 0.35f; v.Pitch = -2; v.HighCut = 5000; }),
        };

        public static List<Voice> BuiltIns() => new List<Voice>
        {
            B("Люди", "mic", "Чистий мікрофон", v => { }),
            // як «Custom Pitch»: один повзунок «Тон» 0…100, 50 — ваш голос
            B("Глибокі", "deep", "Глибокий тон", v => { v.Tone = 30; v.Knobs = "Tone:Тон"; }),
            B("Люди", "announcer", "Диктор", v => { v.Pitch = -2; v.Formant = -1; v.Bass = 4; v.Treble = 2; v.Reverb = 0.12f; v.Room = 0.4f; }),
            B("Люди", "old", "Дідусь", v => { v.Pitch = -2; v.Formant = -1; v.Tremolo = 0.18f; v.HighCut = 5000; }),
            B("Високі", "up", "Вищий", v => { v.Pitch = 4; v.Formant = 3; }),
            B("Високі", "baby", "Дитячий", v => { v.Target = 290; v.Formant = 5; v.Treble = 2; }),
            B("Високі", "chipmunk", "Бурундук", v => { v.Pitch = 11; v.Formant = 8; }),
            B("Високі", "elf", "Ельф", v => { v.Pitch = 5; v.Formant = 6; v.Chorus = 0.35f; v.Reverb = 0.15f; }),
            B("Роботи", "robot", "Робот", v => { v.Robot = 1; v.Ring = 60; v.Flanger = 0.3f; v.Distort = 0.15f; }),
            B("Роботи", "cyborg", "Кіборг", v => { v.Robot = 1; v.Pitch = -3; v.Formant = -2; v.Flanger = 0.4f; v.Reverb = 0.15f; }),
            B("Роботи", "android", "Андроїд", v => { v.Pitch = 2; v.Ring = 180; v.Chorus = 0.3f; v.HighCut = 6000; }),
            B("Роботи", "alien", "Інопланетянин", v => { v.Pitch = 3; v.Ring = 420; v.Flanger = 0.6f; v.Echo = 0.2f; v.EchoMs = 120; }),
            // один «Монстр» замість Демона, Троля, Ведмедя, Мутанта й Володаря безодні
            B("Жахи", "monster", "Монстр", v => { v.Pitch = -9; v.Formant = -5; v.Distort = 0.4f; v.Bass = 5; v.Reverb = 0.3f; v.Room = 0.9f;
                v.Harmony = -12; v.HarmMix = 0.25f;
                v.Knobs = "Pitch:Глибина;Formant:Розмір;Distort:Хрип;HarmMix:Рик;Reverb:Луна;Ring:Метал"; }),
            B("Жахи", "ghost", "Привид", v => { v.Whisper = 1; v.Pitch = 2; v.Reverb = 0.5f; v.Room = 0.9f; v.Echo = 0.3f; v.EchoMs = 350; }),
            B("Жахи", "zombie", "Зомбі", v => { v.Pitch = -4; v.Formant = -2; v.Distort = 0.3f; v.Tremolo = 0.25f; v.HighCut = 3500; }),
            B("Жахи", "whisper", "Шепіт", v => { v.Whisper = 1; v.LowCut = 300; v.Treble = 3; }),
            B("Техніка", "radio", "Рація", v => { v.LowCut = 500; v.HighCut = 2800; v.Distort = 0.45f; v.Hiss = 0.25f; }),
            B("Техніка", "phone", "Телефон", v => { v.LowCut = 400; v.HighCut = 3200; v.Distort = 0.15f; }),
            B("Техніка", "megaphone", "Мегафон", v => { v.LowCut = 650; v.HighCut = 3800; v.Distort = 0.6f; v.Reverb = 0.1f; v.Clip = 0.5f;
                v.Knobs = "Clip:Перегруз;Distort:Хрип;LowCut:Зріз низів;HighCut:Зріз верхів;Reverb:Луна"; }),
            B("Техніка", "astronaut", "Космонавт", v => { v.LowCut = 350; v.HighCut = 3500; v.Distort = 0.25f; v.Hiss = 0.12f; v.Reverb = 0.2f; }),
            B("Техніка", "pilot", "Пілот", v => { v.LowCut = 300; v.HighCut = 3000; v.Distort = 0.3f; v.Hiss = 0.35f; }),
            B("Простір", "cave", "Печера", v => { v.Reverb = 0.55f; v.Room = 0.95f; v.Echo = 0.25f; v.EchoMs = 420; v.EchoFb = 0.4f; }),
            B("Простір", "water", "Під водою", v => { v.HighCut = 600; v.Chorus = 0.8f; v.Tremolo = 0.3f; v.Pitch = -1; }),
            B("Простір", "stadium", "Стадіон", v => { v.Reverb = 0.4f; v.Room = 1f; v.Echo = 0.3f; v.EchoMs = 500; v.EchoFb = 0.3f; v.LowCut = 150; }),
            B("Простір", "hall", "Концертна зала", v => { v.Reverb = 0.35f; v.Room = 0.85f; v.Bass = 2; }),
            B("Простір", "wall", "За стіною", v => { v.HighCut = 900; v.Bass = 3; v.Reverb = 0.1f; }),

            // ---------- Pro ----------
            P("Люди", "studio", "Студійний мікрофон", v => { v.Bass = 4; v.Treble = 4; v.LowCut = 70; v.Reverb = 0.04f; v.Room = 0.3f; }),
            P("Люди", "book", "Оповідач", v => { v.Pitch = -3; v.Formant = -1; v.Bass = 5; v.Treble = 2; v.Reverb = 0.15f; v.Room = 0.5f; }),
            P("Люди", "film", "Голос трейлера", v => { v.Target = 80; v.Formant = -2; v.Bass = 6; v.Distort = 0.08f; v.Reverb = 0.3f; v.Room = 0.85f; }),
            P("Люди", "granny", "Бабуся", v => { v.Target = 205; v.Formant = 2; v.Vibrato = 0.35f; v.VibRate = 6.5f; v.Tremolo = 0.12f; v.Breath = 0.35f; v.LowCut = 120; v.HighCut = 6500; }),
            P("Люди", "teen", "Підліток", v => { v.Pitch = 2; v.Formant = 1.5f; }),
            P("Люди", "girl", "Дівчина", v => { v.Target = 220; v.Formant = 3.2f; v.LowCut = 130; v.Treble = 2; v.Breath = 0.25f; }),
            P("Люди", "woman", "Жінка", v => { v.Target = 195; v.Formant = 2.5f; v.LowCut = 110; v.Treble = 1.5f; v.Breath = 0.2f; }),
            P("Люди", "guy", "Хлопець", v => { v.Target = 115; v.Formant = -3; v.Bass = 2; }),
            P("Люди", "muscle", "Альфа", v => { v.Target = 90; v.Formant = -2.5f; v.Bass = 6; v.Distort = 0.05f; }),
            P("Високі", "anime", "Аніме-дівчина", v => { v.Target = 290; v.Formant = 4.5f; v.Treble = 3; v.Breath = 0.15f; }),
            P("Люди", "hero", "Аніме-герой", v => { v.Pitch = 3; v.Formant = 1; v.Treble = 2; v.Reverb = 0.1f; }),
            P("Високі", "pacifier", "Немовля", v => { v.Target = 400; v.Formant = 7; v.Treble = 2; v.Vibrato = 0.3f; v.VibRate = 7; }),
            P("Високі", "balloon", "Гелій", v => { v.Pitch = 2; v.Formant = 7; }),
            P("Високі", "mouse", "Мишеня", v => { v.Pitch = 12; v.Formant = 9; }),
            P("Високі", "fairy", "Фея", v => { v.Pitch = 6; v.Formant = 5; v.Chorus = 0.4f; v.Reverb = 0.3f; v.Echo = 0.15f; }),
            P("Високі", "toon", "Мультяшка", v => { v.Pitch = 8; v.Formant = 3; v.Vibrato = 0.3f; v.VibRate = 6; }),
            P("Глибокі", "viking", "Вікінг", v => { v.Pitch = -5; v.Formant = -3; v.Distort = 0.1f; v.Reverb = 0.25f; v.Room = 0.8f; }),
            P("Глибокі", "pirate", "Пірат", v => { v.Pitch = -3; v.Formant = -2; v.Distort = 0.15f; v.Reverb = 0.1f; v.Vibrato = 0.15f; v.VibRate = 4; }),
            P("Роботи", "ai", "ШІ-асистент", v => { v.Formant = 1; v.Tune = 1; v.Chorus = 0.2f; v.Treble = 2; }),
            P("Роботи", "battlebot", "Бойовий бот", v => { v.Robot = 1; v.Pitch = -4; v.Ring = 40; v.Distort = 0.3f; v.Reverb = 0.1f; }),
            P("Роботи", "evilai", "Злий ШІ", v => { v.Pitch = -2; v.Harmony = -12; v.HarmMix = 0.5f; v.Ring = 90; v.Flanger = 0.3f; }),
            P("Роботи", "pixel", "8-біт", v => { v.Pitch = 3; v.Formant = 2; v.Crush = 0.6f; }),
            P("Роботи", "glitch", "Глюк", v => { v.Crush = 0.35f; v.Ring = 220; v.Tremolo = 0.5f; v.Flanger = 0.3f; }),
            P("Роботи", "droid", "Дроїд", v => { v.Robot = 1; v.Pitch = 4; v.Ring = 700; }),
            P("Роботи", "vocoder", "Вокодер", v => { v.Tune = 1; v.Ring = 110; v.Chorus = 0.4f; }),
            P("Жахи", "shadow", "Тінь", v => { v.Whisper = 1; v.Pitch = -6; v.Reverb = 0.5f; v.Room = 0.9f; }),
            P("Жахи", "possessed", "Одержимий", v => { v.Pitch = -3; v.Harmony = -12; v.HarmMix = 0.7f; v.Distort = 0.2f; v.Reverb = 0.3f; }),
            P("Жахи", "doll", "Моторошна лялька", v => { v.Pitch = 6; v.Formant = 4; v.Vibrato = 0.4f; v.VibRate = 3; v.Ring = 30; v.Reverb = 0.35f; }),
            P("Жахи", "clown", "Блазень", v => { v.Pitch = 5; v.Formant = 2; v.Vibrato = 0.6f; v.VibRate = 7; v.Distort = 0.1f; v.Reverb = 0.2f; }),
            P("Жахи", "vampire", "Вампір", v => { v.Pitch = -3; v.Formant = -1; v.Reverb = 0.4f; v.Room = 0.95f; v.Echo = 0.15f; }),
            P("Жахи", "witch", "Відьма", v => { v.Pitch = 4; v.Formant = 1; v.Vibrato = 0.5f; v.VibRate = 6; v.Distort = 0.1f; }),
            P("Техніка", "policeradio", "Поліцейська рація", v => { v.LowCut = 600; v.HighCut = 3000; v.Distort = 0.5f; v.Hiss = 0.4f; v.Reverb = 0.05f; }),
            P("Техніка", "oldradio", "Старе радіо", v => { v.LowCut = 400; v.HighCut = 3500; v.Distort = 0.25f; v.Hiss = 0.4f; v.Tremolo = 0.05f; }),
            P("Техніка", "cheapmic", "Дешевий мікрофон", v => { v.LowCut = 300; v.HighCut = 4500; v.Distort = 0.35f; v.Hiss = 0.15f; }),
            P("Техніка", "badsignal", "Поганий зв'язок", v => { v.LowCut = 350; v.HighCut = 3000; v.Crush = 0.4f; v.Tremolo = 0.4f; }),
            P("Техніка", "fighter", "Пілот винищувача", v => { v.Pitch = -1; v.LowCut = 400; v.HighCut = 3200; v.Distort = 0.35f; v.Hiss = 0.2f; }),
            P("Техніка", "captain", "Командир корабля", v => { v.Pitch = -2; v.LowCut = 250; v.HighCut = 5000; v.Distort = 0.15f; v.Bass = 2; v.Reverb = 0.15f; }),
            P("Техніка", "fan", "Вентилятор", v => { v.Tremolo = 0.8f; }),
            P("Техніка", "pipe", "Металева труба", v => { v.LowCut = 300; v.Echo = 0.45f; v.EchoMs = 25; v.EchoFb = 0.7f; }),
            B("Техніка", "station", "Вокзал", v => { v.LowCut = 500; v.HighCut = 4000; v.Reverb = 0.45f; v.Room = 1; v.Echo = 0.2f; v.EchoMs = 450; }),
            P("Музика", "autotune", "Автотюн", v => { v.Tune = 1; v.Reverb = 0.12f; }),
            P("Музика", "trap", "Трап", v => { v.Pitch = -2; v.Tune = 1; v.Bass = 4; v.Harmony = 12; v.HarmMix = 0.25f; v.Reverb = 0.1f; }),
            P("Музика", "harmony", "Гармонія", v => { v.Harmony = 7; v.HarmMix = 0.6f; v.Reverb = 0.2f; }),
            P("Музика", "duet", "Дует", v => { v.Harmony = -12; v.HarmMix = 0.6f; }),
            P("Музика", "choir", "Хор", v => { v.Chorus = 1; v.Harmony = 12; v.HarmMix = 0.3f; v.Reverb = 0.35f; v.Room = 0.8f; }),
            P("Музика", "opera", "Оперний співак", v => { v.Vibrato = 0.5f; v.VibRate = 5.5f; v.Bass = 2; v.Reverb = 0.4f; v.Room = 0.9f; }),
            P("Музика", "wah", "Вау-вау", v => { v.Wah = 0.9f; }),
            P("Музика", "disco", "Диско", v => { v.Tune = 0.6f; v.Flanger = 0.4f; v.Echo = 0.2f; v.EchoMs = 250; }),
            P("Фан", "gnome", "Гном", v => { v.Pitch = 7; v.Formant = -4; v.Bass = 2; }),
            P("Фан", "hamster", "Хом'як", v => { v.Pitch = 9; v.Formant = 6; v.Tremolo = 0.15f; }),
            P("Фан", "duck", "Каченя", v => { v.Pitch = 6; v.Formant = 5; v.LowCut = 800; v.Distort = 0.3f; }),
            P("Фан", "cat", "Котик", v => { v.Pitch = 6; v.Formant = 4; v.Vibrato = 0.4f; v.VibRate = 5; }),
            P("Фан", "dog", "Песик", v => { v.Pitch = -2; v.Formant = 2; v.Distort = 0.25f; }),
            P("Фан", "loud", "Кричалка", v => { v.Distort = 0.9f; v.Bass = 6; v.Treble = 6; }),
            P("Фан", "slime", "Слизень", v => { v.Pitch = -4; v.Formant = 4; v.Flanger = 0.5f; v.Chorus = 0.4f; }),
            B("Простір", "cathedral", "Собор", v => { v.Reverb = 0.7f; v.Room = 1; v.Bass = 2; }),
            P("Простір", "bath", "Ванна кімната", v => { v.Reverb = 0.4f; v.Room = 0.25f; v.Treble = 2; }),
            P("Простір", "tunnel", "Тунель", v => { v.Echo = 0.4f; v.EchoMs = 180; v.EchoFb = 0.5f; v.Reverb = 0.3f; }),
            P("Простір", "space", "Відкритий космос", v => { v.Pitch = -1; v.Flanger = 0.2f; v.Echo = 0.5f; v.EchoMs = 600; v.EchoFb = 0.6f; v.Reverb = 0.5f; v.Room = 1; }),
        };
    }

    /// <summary>Біквадратний фільтр (формули RBJ).</summary>
    class Biquad
    {
        float b0 = 1, b1, b2, a1, a2, z1, z2;
        public bool On;

        public void Set(string type, float f, float sr, float q = 0.707f, float gainDb = 0)
        {
            On = f > 0;
            if (!On) return;
            f = Math.Min(f, sr * 0.45f);
            double w = 2 * Math.PI * f / sr, cs = Math.Cos(w), sn = Math.Sin(w), al = sn / (2 * q), A = Math.Pow(10, gainDb / 40);
            double B0, B1, B2, A0, A1, A2;
            switch (type)
            {
                case "lp": B0 = (1 - cs) / 2; B1 = 1 - cs; B2 = (1 - cs) / 2; A0 = 1 + al; A1 = -2 * cs; A2 = 1 - al; break;
                case "hp": B0 = (1 + cs) / 2; B1 = -(1 + cs); B2 = (1 + cs) / 2; A0 = 1 + al; A1 = -2 * cs; A2 = 1 - al; break;
                case "ls":
                {
                    double sq = 2 * Math.Sqrt(A) * al;
                    B0 = A * ((A + 1) - (A - 1) * cs + sq); B1 = 2 * A * ((A - 1) - (A + 1) * cs); B2 = A * ((A + 1) - (A - 1) * cs - sq);
                    A0 = (A + 1) + (A - 1) * cs + sq; A1 = -2 * ((A - 1) + (A + 1) * cs); A2 = (A + 1) + (A - 1) * cs - sq;
                    break;
                }
                default: // "hs"
                {
                    double sq = 2 * Math.Sqrt(A) * al;
                    B0 = A * ((A + 1) + (A - 1) * cs + sq); B1 = -2 * A * ((A - 1) + (A + 1) * cs); B2 = A * ((A + 1) + (A - 1) * cs - sq);
                    A0 = (A + 1) - (A - 1) * cs + sq; A1 = 2 * ((A - 1) - (A + 1) * cs); A2 = (A + 1) - (A - 1) * cs - sq;
                    break;
                }
            }
            b0 = (float)(B0 / A0); b1 = (float)(B1 / A0); b2 = (float)(B2 / A0); a1 = (float)(A1 / A0); a2 = (float)(A2 / A0);
        }

        public float Run(float x)
        {
            if (!On) return x;
            float y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            // наддрібні числа після гучного звуку й тиші дуже гальмують процесор — обнуляємо їх
            if (z1 > -1e-18f && z1 < 1e-18f) z1 = 0;
            if (z2 > -1e-18f && z2 < 1e-18f) z2 = 0;
            return y;
        }

        public void Clear() { z1 = z2 = 0; }
    }

    /// <summary>
    /// Природна зміна висоти голосу (TD-PSOLA): голос ріжеться на окремі періоди коливань зв'язок,
    /// і вони накладаються ближче чи далі один від одного. Звучить як справжній нижчий чи вищий голос,
    /// без «металевого» відтінку фазового вокодера. Тембр (форманти) змінюється розтягуванням самих шматочків.
    /// </summary>
    class Psola
    {
        const int N = 1 << 15, Mask = N - 1;
        public readonly int HMax, Delay;
        readonly float[] buf = new float[N], lp = new float[N], acc = new float[N], ws = new float[N];
        // фільтр до 900 Гц (двічі) для пошуку висоти: шум і високі частоти не заважають
        readonly float b0, b1, b2, a1, a2;
        float z0, z1, z2, z3;
        int hold;
        readonly float[] dec = new float[512], dif = new float[200], cmn = new float[200];
        long inPos, lastEst = -100000;
        double nextMark, ts, T = 240;
        bool voiced, prevVoiced;
        readonly double[] mPos = new double[64], mT = new double[64];
        readonly bool[] mV = new bool[64];
        int mHead, mCount;
        public float Alpha = 1, Beta = 1;
        public float VibDepth, VibRate = 5.5f, Tune;   // вібрато (півтони, Гц) і автотюн (0…1)
        public float TargetHz;                          // бажана середня висота голосу, Гц (0 — вимк.)
        double logAvg; int nAvg;                        // середня висота вхідного голосу (логарифм)

        /// <summary>Переносить уже виміряну середню висоту голосу з попереднього обробника.</summary>
        public void InheritAverage(Psola o) { if (o != null) { logAvg = o.logAvg; nAvg = o.nAvg; } }

        public Psola(int hmax)
        {
            HMax = hmax; Delay = 2 * hmax + 6;
            double w = 2 * Math.PI * 900 / 48000, al = Math.Sin(w) / (2 * 0.707), cs = Math.Cos(w), a0 = 1 + al;
            b0 = (float)((1 - cs) / 2 / a0); b1 = (float)((1 - cs) / a0); b2 = b0;
            a1 = (float)(-2 * cs / a0); a2 = (float)((1 - al) / a0);
        }

        public void Process(float[] x, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float v0 = x[i];
                buf[inPos & Mask] = v0;
                float y = b0 * v0 + z0; z0 = b1 * v0 - a1 * y + z1; z1 = b2 * v0 - a2 * y;
                float y2 = b0 * y + z2; z2 = b1 * y - a1 * y2 + z3; z3 = b2 * y - a2 * y2;
                lp[inPos & Mask] = y2;
                inPos++;
                if (inPos - lastEst >= 240) { lastEst = inPos; Detect(inPos - 1024); }
                Synth();
                long t = inPos - Delay;
                if (t >= 0)
                {
                    int k = (int)(t & Mask);
                    float w = ws[k];
                    x[i] = acc[k] / Math.Max(w, 1f) * 1.25f;     // 1.25 — щоб змінений голос не був тихішим
                    acc[k] = 0; ws[k] = 0;
                }
                else x[i] = 0;
            }
        }

        /// <summary>Висота основного тону (алгоритм YIN на звуці, проріджену в 4 рази).</summary>
        void Detect(long center)
        {
            long st = center - 1024;
            double energy = 0;
            for (int i = 0; i < 512; i++)
            {
                float v = lp[(st + i * 4) & Mask];
                dec[i] = v; energy += v * v;
            }
            energy = Math.Sqrt(energy / 512);
            const int tmin = 28, tmax = 184, w = 512 - tmax;
            for (int t = 1; t <= tmax; t++)
            {
                float s = 0;
                for (int i = 0; i < w; i++) { float d = dec[i] - dec[i + t]; s += d * d; }
                dif[t] = s;
            }
            float run = 0;
            for (int t = 1; t <= tmax; t++) { run += dif[t]; cmn[t] = run > 1e-12f ? dif[t] * t / run : 1; }
            int best = -1;
            float mn = 1;
            for (int t = tmin; t < tmax; t++) if (cmn[t] < mn) mn = cmn[t];
            // поріг відносно найкращого збігу: працює і з шумом у кімнаті, і з тихим мікрофоном
            if (energy > 1e-5 && mn < 0.5f)
                for (int t = tmin; t < tmax; t++)
                    if (cmn[t] < mn + 0.1f)
                    {
                        while (t + 1 < tmax && cmn[t + 1] < cmn[t]) t++;
                        best = t; break;
                    }
            prevVoiced = voiced;
            if (best > 0) hold = 8;
            else if (hold > 0) hold--;
            voiced = best > 0 || hold > 0;      // короткі збої визначення не «вимикають» зміну голосу
            if (best <= 0) return;
            float a = cmn[best - 1], b = cmn[best], c = cmn[best + 1], den = a - 2 * b + c;
            double est = (best + (Math.Abs(den) > 1e-12f ? 0.5 * (a - c) / den : 0)) * 4;
            if (!(est >= 80 && est <= 900)) return;          // збій визначення (у т.ч. «не число») — ігноруємо
            T = prevVoiced ? 0.5 * est + 0.5 * T : est;
            // середня висота голосу: спершу просте середнє, далі повільно, без «стрибків» через октаву
            double lf = Math.Log(48000 / est);
            if (nAvg == 0) logAvg = lf;
            else if (nAvg < 200) logAvg += (lf - logAvg) / (nAvg + 1);
            else if (Math.Abs(lf - logAvg) < 0.5) logAvg += (lf - logAvg) * 0.005;
            nAvg++;
        }

        void Synth()
        {
            long limit = inPos - HMax - 2;          // далі вхідного звуку ще немає
            if (!(T >= 80 && T <= 900)) T = 240;
            if (double.IsNaN(nextMark) || double.IsNaN(ts) || nextMark < limit - N / 2 || ts < limit - N / 2)
            {
                nextMark = ts = limit; mCount = 0;    // щось збилося — починаємо розмітку заново, без зависання
            }
            int guard = 0;
            while (nextMark <= limit)
            {
                if (++guard > 4096) { nextMark = limit + 240; break; }
                int k = (mHead + mCount) % 64;
                if (mCount == 64) { mHead = (mHead + 1) % 64; mCount--; k = (mHead + mCount) % 64; }
                mPos[k] = nextMark; mT[k] = T; mV[k] = voiced; mCount++;
                nextMark += voiced ? T : 240;
            }
            while (ts <= limit && mCount > 0)
            {
                // найближча позначка періоду у вхідному звуці
                int bi = mHead; double bd = double.MaxValue;
                for (int j = 0; j < mCount; j++)
                {
                    int k = (mHead + j) % 64;
                    double d = Math.Abs(mPos[k] - ts);
                    if (d < bd) { bd = d; bi = k; }
                }
                double ta = mPos[bi], tp = mT[bi], step, h;
                // шматочок завжди завширшки в один період (±T): саме так голос стає нижчим чи вищим, а не повторює старий тон
                if (mV[bi])
                {
                    double a = Alpha;
                    // бажана висота: зсув рахуємо від вашої середньої висоти, тож інтонація лишається вашою
                    if (TargetHz > 0 && nAvg > 0) a *= Math.Min(3.0, Math.Max(0.35, TargetHz / Math.Exp(logAvg)));
                    if (VibDepth > 0) a *= Math.Pow(2, VibDepth * Math.Sin(2 * Math.PI * VibRate * ts / 48000) / 12);
                    if (Tune > 0)
                    {
                        // автотюн: підтягуємо висоту до найближчої ноти
                        double fo = 48000 / tp * a, midi = 69 + 12 * Math.Log(fo / 440, 2), tg = midi + (Math.Round(midi) - midi) * Tune;
                        a *= Math.Pow(2, (tg - midi) / 12);
                    }
                    step = tp / a; h = tp / Beta;
                }
                else { step = 240; h = 240 / Beta; }    // шиплячі й тиша: без зміни висоти
                if (!(step >= 16 && step <= 4096)) step = 240;      // «не число» чи нуль тут означали б вічний цикл
                if (!(h >= 8 && h <= 8192)) h = 240;
                double hout = Math.Min(HMax, h);
                if (hout * Beta > HMax) hout = HMax / Beta;
                int hi = (int)hout;
                long center = (long)Math.Round(ts);
                for (int j = -hi; j <= hi; j++)
                {
                    double cw = Math.Cos(Math.PI * j / (2 * hout));
                    float w = (float)(cw * cw);
                    double src = ta + j * (double)Beta;
                    long i0 = (long)Math.Floor(src);
                    float fr = (float)(src - i0);
                    float a = buf[i0 & Mask], b = buf[(i0 + 1) & Mask];
                    int k = (int)((center + j) & Mask);
                    acc[k] += (a + (b - a) * fr) * w;
                    ws[k] += w;
                }
                ts += step;
            }
        }
    }

    /// <summary>
    /// Спектральна обробка (фазовий вокодер): висота голосу з окремим керуванням тембром (формантами),
    /// роботизація, шепіт і шумоподавлення.
    /// </summary>
    class Spectral
    {
        readonly int N, half, hop, osamp = 4, latency;
        readonly float sr, freqPerBin, expct;
        readonly float[] inF, outF, re, im, acc, lastPh, sumPh, aMag, aFreq, sMag, sFreq, win, env, noise, cosT, sinT;
        readonly int[] rev;
        int rover;
        readonly Random rnd = new Random();
        public float Pitch = 1, Formant = 1, Denoise;
        public bool Robot, Whisper;

        public Spectral(int n, float sampleRate)
        {
            N = n; half = n / 2; hop = n / osamp; sr = sampleRate;
            latency = N - hop; rover = latency;
            freqPerBin = sr / N; expct = (float)(2 * Math.PI * hop / N);
            inF = new float[N]; outF = new float[N]; re = new float[N]; im = new float[N]; acc = new float[2 * N];
            lastPh = new float[half + 1]; sumPh = new float[half + 1]; aMag = new float[half + 1]; aFreq = new float[half + 1];
            sMag = new float[half + 1]; sFreq = new float[half + 1]; env = new float[half + 1]; noise = new float[half + 1];
            win = new float[N];
            for (int k = 0; k < N; k++) win[k] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * k / N));
            for (int k = 0; k <= half; k++) noise[k] = 1e-3f;
            cosT = new float[half]; sinT = new float[half];
            for (int k = 0; k < half; k++) { cosT[k] = (float)Math.Cos(2 * Math.PI * k / N); sinT[k] = (float)Math.Sin(2 * Math.PI * k / N); }
            rev = new int[N];
            int bits = (int)Math.Round(Math.Log(N, 2));
            for (int i = 0; i < N; i++)
            {
                int r = 0;
                for (int b = 0; b < bits; b++) if ((i & (1 << b)) != 0) r |= 1 << (bits - 1 - b);
                rev[i] = r;
            }
        }

        public void Process(float[] x, int n)
        {
            for (int i = 0; i < n; i++)
            {
                inF[rover] = x[i];
                x[i] = outF[rover - latency];
                rover++;
                if (rover >= N) { rover = latency; Frame(); }
            }
        }

        void Fft(bool inverse)
        {
            for (int i = 0; i < N; i++)
            {
                int j = rev[i];
                if (j > i) { float t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }
            for (int size = 2; size <= N; size <<= 1)
            {
                int hs = size >> 1, step = N / size;
                for (int st = 0; st < N; st += size)
                    for (int k = 0; k < hs; k++)
                    {
                        float wr = cosT[k * step], wi = inverse ? sinT[k * step] : -sinT[k * step];
                        int a = st + k, b = a + hs;
                        float tr = re[b] * wr - im[b] * wi, ti = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti;
                        re[a] += tr; im[a] += ti;
                    }
            }
        }

        void Frame()
        {
            for (int k = 0; k < N; k++) { re[k] = inF[k] * win[k]; im[k] = 0; }
            Fft(false);

            // аналіз: амплітуда й справжня частота кожної смуги
            for (int k = 0; k <= half; k++)
            {
                float mag = 2 * (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                float ph = (float)Math.Atan2(im[k], re[k]);
                float d = ph - lastPh[k];
                lastPh[k] = ph;
                d -= k * expct;
                int qpd = (int)(d / Math.PI);
                if (qpd >= 0) qpd += qpd & 1; else qpd -= qpd & 1;
                d -= (float)(Math.PI * qpd);
                d = osamp * d / (float)(2 * Math.PI);
                aFreq[k] = k * freqPerBin + d * freqPerBin;

                if (Denoise > 0)
                {
                    // мінімальна статистика: шум повільно росте, швидко падає
                    if (mag < noise[k]) noise[k] = noise[k] * 0.8f + mag * 0.2f;
                    else noise[k] *= 1.0025f;
                    float sub = noise[k] * (1.2f + 2.3f * Denoise);
                    mag = mag > sub ? mag - sub : mag * 0.05f;
                }
                aMag[k] = mag;
            }

            bool shift = Math.Abs(Pitch - 1) > 0.001f || Math.Abs(Formant - 1) > 0.001f;
            if (shift)
            {
                // обвідна спектра (форманти): згладжування амплітуд
                int w = Math.Max(2, N / 160);
                float run = 0; int cnt = 0;
                for (int k = 0; k <= Math.Min(half, w); k++) { run += aMag[k]; cnt++; }
                for (int k = 0; k <= half; k++)
                {
                    env[k] = Math.Max(1e-7f, run / cnt);
                    int add = k + w + 1, rem = k - w;
                    if (add <= half) { run += aMag[add]; cnt++; }
                    if (rem >= 0) { run -= aMag[rem]; cnt--; }
                }
                Array.Clear(sMag, 0, sMag.Length);
                Array.Clear(sFreq, 0, sFreq.Length);
                for (int k = 0; k <= half; k++)
                {
                    int idx = (int)(k * Pitch + 0.5f);
                    if (idx > half) break;
                    float exc = aMag[k] / env[k];           // «збудження» без формант
                    if (exc > sMag[idx]) { sMag[idx] = exc; sFreq[idx] = aFreq[k] * Pitch; }
                }
                // накладаємо обвідну, розтягнуту на коефіцієнт тембру
                for (int k = 0; k <= half; k++)
                {
                    float src = k / Formant;
                    int a = (int)src;
                    float e;
                    if (a >= half) e = env[half];
                    else { float t = src - a; e = env[a] + (env[a + 1] - env[a]) * t; }
                    sMag[k] *= e;
                }
            }
            else
            {
                Array.Copy(aMag, sMag, half + 1);
                Array.Copy(aFreq, sFreq, half + 1);
            }

            // синтез
            for (int k = 0; k <= half; k++)
            {
                float mag = sMag[k], ph;
                if (Robot) ph = 0;                                             // однакова фаза щокадру: монотонний робот
                else if (Whisper) ph = (float)(rnd.NextDouble() * 2 * Math.PI); // випадкова фаза: шепіт
                else
                {
                    float d = sFreq[k] - k * freqPerBin;
                    d /= freqPerBin;
                    d = (float)(2 * Math.PI * d / osamp);
                    d += k * expct;
                    sumPh[k] += d;
                    if (sumPh[k] > 1000f || sumPh[k] < -1000f) sumPh[k] = (float)Math.IEEERemainder(sumPh[k], 2 * Math.PI);
                    ph = sumPh[k];
                }
                re[k] = mag * (float)Math.Cos(ph);
                im[k] = mag * (float)Math.Sin(ph);
            }
            for (int k = half + 1; k < N; k++) { re[k] = 0; im[k] = 0; }
            Fft(true);

            float scale = 2f / (half * osamp) / 1.5f;   // вікно Ганна двічі з перекриттям 75 % дає підсилення 1,5
            for (int k = 0; k < N; k++) acc[k] += win[k] * re[k] * scale;
            for (int k = 0; k < hop; k++) outF[k] = acc[k];
            Array.Copy(acc, hop, acc, 0, N);
            Array.Clear(acc, N, hop);
            Array.Copy(inF, hop, inF, 0, latency);
        }
    }

    /// <summary>Лінія затримки для луни, хорусу, флэнжера.</summary>
    class Delay
    {
        readonly float[] buf;
        int pos;
        public Delay(int len) { buf = new float[len]; }
        public void Push(float x) { if (x > -1e-18f && x < 1e-18f) x = 0; buf[pos] = x; pos = (pos + 1) % buf.Length; }
        public void Clear() { Array.Clear(buf, 0, buf.Length); }
        public float Tap(float samples)
        {
            float p = pos - 1 - samples;
            while (p < 0) p += buf.Length;
            int a = (int)p; float t = p - a;
            float x0 = buf[a % buf.Length], x1 = buf[(a + 1) % buf.Length];
            return x0 + (x1 - x0) * t;
        }
    }

    /// <summary>Реверберація на зразок Freeverb (моно).</summary>
    class Reverb
    {
        readonly float[][] comb; readonly int[] ci; readonly float[] store;
        readonly float[][] ap; readonly int[] ai;
        public float Room = 0.6f, Damp = 0.3f;

        public Reverb(float sr)
        {
            int[] cl = { 1557, 1617, 1491, 1422, 1277, 1356 }, al = { 556, 441 };
            float k = sr / 44100f;
            comb = new float[cl.Length][]; ci = new int[cl.Length]; store = new float[cl.Length];
            for (int i = 0; i < cl.Length; i++) comb[i] = new float[(int)(cl[i] * k)];
            ap = new float[al.Length][]; ai = new int[al.Length];
            for (int i = 0; i < al.Length; i++) ap[i] = new float[(int)(al[i] * k)];
        }

        public float Run(float x)
        {
            float fb = 0.7f + Room * 0.28f, outp = 0, inp = x * 0.015f;
            for (int i = 0; i < comb.Length; i++)
            {
                var b = comb[i];
                float y = b[ci[i]];
                store[i] = y * (1 - Damp) + store[i] * Damp;
                if (store[i] > -1e-18f && store[i] < 1e-18f) store[i] = 0;
                b[ci[i]] = inp + store[i] * fb;
                ci[i] = (ci[i] + 1) % b.Length;
                outp += y;
            }
            for (int i = 0; i < ap.Length; i++)
            {
                var b = ap[i];
                float bo = b[ai[i]];
                b[ai[i]] = outp + bo * 0.5f;
                ai[i] = (ai[i] + 1) % b.Length;
                outp = bo - outp;
            }
            return outp;
        }

        public void Clear()
        {
            foreach (var b in comb) Array.Clear(b, 0, b.Length);
            foreach (var b in ap) Array.Clear(b, 0, b.Length);
            Array.Clear(store, 0, store.Length);
        }
    }

    /// <summary>Звук із саундборду, що зараз грає.</summary>
    class Playing { public float[] Data; public int Pos; public float Vol; public object Key; public bool Loop; }

    /// <summary>Увесь ланцюжок обробки голосу.</summary>
    class Engine
    {
        public const int SR = 48000;
        readonly object gate = new object();
        Spectral spec;
        int specSize;
        Psola psola, psola2;
        bool psolaOn, harmOn;
        string psolaVoice = "";
        float[] harmBuf = new float[0];
        float crushHold, envWah, svfLow, svfBand, envBreath;
        readonly Biquad breathHp = new Biquad(), breathLp = new Biquad();
        int crushCount;
        readonly Biquad hp = new Biquad(), lp = new Biquad(), ls = new Biquad(), hs = new Biquad(), hp2 = new Biquad(), dc = new Biquad();
        readonly Delay chorus = new Delay(SR / 10), echo = new Delay(SR * 2);
        readonly Reverb reverb = new Reverb(SR);
        readonly Random rnd = new Random();
        readonly List<Playing> playing = new List<Playing>();
        double t;
        float gateGain, limGain = 1, flPrev;
        int version = -1;
        float[] work = new float[0];

        public Voice V = new Voice();
        public int Version;               // збільшується, коли змінюються параметри
        public bool Enabled = true;       // ефекти голосу
        public bool Muted;                // вимкнений мікрофон
        public float InGain = 1, OutGain = 1;
        public float GateDb = -60;        // поріг шумового гейту, дБ (−60 — вимк.)
        public float Denoise;             // 0…1
        public bool Limiter = true;
        public bool LowLatency;
        public volatile float InLevel, OutLevel;

        void Configure()
        {
            int want = LowLatency ? 512 : 1024;
            if (spec == null || specSize != want) { spec = new Spectral(want, SR); specSize = want; }
            spec.Pitch = (float)Math.Pow(2, V.PitchTotal / 12.0);
            spec.Formant = (float)Math.Pow(2, V.FormantTotal / 12.0);
            spec.Robot = V.Robot > 0.5f;
            int hmax = LowLatency ? 512 : 768;
            if (psola == null || psola.HMax != hmax) psola = new Psola(hmax);
            psola.Alpha = spec.Pitch;
            psola.Beta = spec.Formant;
            psola.VibDepth = V.Vibrato; psola.VibRate = Math.Max(0.5f, V.VibRate); psola.Tune = V.Tune; psola.TargetHz = V.Target;
            breathHp.Set("hp", 1800, SR); breathLp.Set("lp", 7000, SR);
            if (psola2 == null || psola2.HMax != hmax) psola2 = new Psola(hmax);
            psola2.Alpha = spec.Pitch * (float)Math.Pow(2, V.Harmony / 12.0);
            psola2.Beta = spec.Formant;
            psola2.VibDepth = V.Vibrato; psola2.VibRate = psola.VibRate; psola2.Tune = V.Tune; psola2.TargetHz = V.Target;
            spec.Whisper = V.Whisper > 0.5f;
            hp.Set("hp", V.LowCut, SR);
            lp.Set("lp", V.HighCut, SR);
            ls.Set("ls", Math.Abs(V.Bass) > 0.1f ? 180 : 0, SR, 0.707f, V.Bass);
            hs.Set("hs", Math.Abs(V.Treble) > 0.1f ? 3500 : 0, SR, 0.707f, V.Treble);
            hp2.Set("hp", V.LowCut > 0 ? V.LowCut : 0, SR);
            dc.Set("hp", 30, SR);
            reverb.Room = V.Room;
            version = Version;
        }

        /// <summary>Зупинити конкретний звук.</summary>
        public void Stop(object key) { lock (gate) playing.RemoveAll(p => p.Key == key); }

        /// <summary>Скільки вже відіграно (0…1), або -1, якщо звук не грає.</summary>
        public float Progress(object key)
        {
            lock (gate)
                foreach (var p in playing)
                    if (p.Key == key && p.Data.Length > 0) return p.Pos / (float)p.Data.Length;
            return -1;
        }

        public bool AnyPlaying { get { lock (gate) return playing.Count > 0; } }

        public void Play(float[] data, float vol, object key, bool loop)
        {
            lock (gate) playing.Add(new Playing { Data = data, Vol = vol, Key = key, Loop = loop });
        }

        public void Play(float[] data, float vol)
        {
            lock (gate) playing.Add(new Playing { Data = data, Vol = vol });
        }

        public void StopSounds() { lock (gate) playing.Clear(); }

        // ---------- самовідновлення ----------
        volatile bool resetRequested;
        public volatile int Resets, Errors;          // скільки разів обробка «збивалася» і скидалася
        public volatile string LastProblem = "";
        int deadMs;                                  // скільки мс голос є, а на виході тиша

        /// <summary>Попросити скинути весь стан обробки (з будь-якого потоку).</summary>
        public void RequestReset() { resetRequested = true; }

        /// <summary>Скидає стан усіх фільтрів, луни, реверберації й зміни висоти. Налаштування голосу не змінюються.</summary>
        void ResetState()
        {
            spec = null; psola = null; psola2 = null; psolaOn = harmOn = false; psolaVoice = "";
            crushHold = envWah = svfLow = svfBand = envBreath = 0; crushCount = 0;
            breathHp.Clear(); breathLp.Clear();
            hp.Clear(); lp.Clear(); ls.Clear(); hs.Clear(); hp2.Clear(); dc.Clear();
            chorus.Clear(); echo.Clear(); reverb.Clear();
            gateGain = 0; limGain = 1; flPrev = 0; deadMs = 0;
            version = -1;
        }

        /// <summary>Обробляє блок з мікрофона й повертає блок для віртуального мікрофона.</summary>
        public void Process(short[] input, short[] output, bool pttOpen)
        {
            try
            {
                if (resetRequested) { resetRequested = false; ResetState(); }
                ProcessCore(input, output, pttOpen);
            }
            catch (Exception ex)
            {
                // помилка в обробці не повинна «вбивати» звук до перезапуску програми
                Errors++; LastProblem = ex.GetType().Name + ": " + ex.Message + " @ " + (ex.StackTrace ?? "").Split('\n')[0].Trim();
                try { ResetState(); } catch { }
                Array.Clear(output, 0, output.Length);
            }
        }

        void ProcessCore(short[] input, short[] output, bool pttOpen)
        {
            int n = input.Length;
            if (work.Length != n) work = new float[n];
            var x = work;
            if (version != Version) Configure();
            float peakIn = 0;
            for (int i = 0; i < n; i++) { x[i] = input[i] / 32768f * InGain; float a = Math.Abs(x[i]); if (a > peakIn) peakIn = a; }
            InLevel = Math.Max(peakIn, InLevel * 0.85f);

            for (int i = 0; i < n; i++) x[i] = dc.Run(x[i]);

            // шумовий гейт: тихіше порогу — тиша
            if (GateDb > -59)
            {
                float th = (float)Math.Pow(10, GateDb / 20);
                for (int i = 0; i < n; i++)
                {
                    float target = Math.Abs(x[i]) > th ? 1 : 0;
                    gateGain += (target - gateGain) * (target > gateGain ? 0.02f : 0.0004f);
                    if (gateGain < 1e-6f) gateGain = 0;
                    x[i] *= gateGain;
                }
            }

            float peakDsp = 0;
            for (int i = 0; i < n; i++) { float a = Math.Abs(x[i]); if (a > peakDsp) peakDsp = a; }

            var v = V;
            bool fx = Enabled;
            spec.Denoise = Denoise;
            bool special = v.Robot > 0.5f || v.Whisper > 0.5f;
            bool harm = fx && !special && Math.Abs(v.Harmony) > 0.01f && v.HarmMix > 0;
            bool shift = Math.Abs(v.PitchTotal) > 0.01f || Math.Abs(v.FormantTotal) > 0.01f || v.Vibrato > 0 || v.Tune > 0 || v.Target > 0 || harm;
            // звичайна зміна висоти й тембру — природним PSOLA; робот і шепіт — спектрально.
            // Коли повзунок «Тон» проходить через середину, обробку не вимикаємо: інакше голос «клацне» й стрибне затримка.
            bool usePsola = fx && !special && (shift || (psolaOn && v.Name == psolaVoice));
            if (usePsola) psolaVoice = v.Name;
            bool needSpec = Denoise > 0 || (fx && special);
            if (needSpec)
            {
                if (!fx || usePsola) { spec.Pitch = 1; spec.Formant = 1; }
                else { spec.Pitch = psola.Alpha; spec.Formant = psola.Beta; }
                if (!fx) { spec.Robot = false; spec.Whisper = false; version = -1; }
                spec.Process(x, n);
            }
            if (usePsola)
            {
                if (!psolaOn)
                {
                    // без залишків старого звуку
                    var old = psola;
                    psola = new Psola(old.HMax) { Alpha = old.Alpha, Beta = old.Beta, VibDepth = old.VibDepth, VibRate = old.VibRate, Tune = old.Tune, TargetHz = old.TargetHz };
                    psola.InheritAverage(old);
                    psolaOn = true; harmOn = false;
                }
                if (harm)
                {
                    // затримка в обох однакова, тож свіжий другий голос одразу збігається з головним
                    if (!harmOn)
                    {
                        psola2 = new Psola(psola2.HMax) { Alpha = psola2.Alpha, Beta = psola2.Beta, VibDepth = psola2.VibDepth, VibRate = psola2.VibRate, Tune = psola2.Tune, TargetHz = psola2.TargetHz };
                        psola2.InheritAverage(psola);
                        harmOn = true;
                    }
                    // другий голос (гармонія / дубль) — той самий звук, зсунутий на інтервал
                    if (harmBuf.Length != n) harmBuf = new float[n];
                    Array.Copy(x, harmBuf, n);
                    psola2.Process(harmBuf, n);
                }
                else harmOn = false;
                psola.Process(x, n);
                if (harm)
                {
                    float m = Math.Min(1, v.HarmMix);
                    for (int i = 0; i < n; i++) x[i] = x[i] * (1 - m * 0.35f) + harmBuf[i] * m * 0.8f;
                }
            }
            else psolaOn = false;

            if (fx)
            {
                for (int i = 0; i < n; i++)
                {
                    float s = x[i];
                    t += 1.0 / SR;
                    if (v.Ring > 0) s *= (float)Math.Sin(2 * Math.PI * v.Ring * t) * 0.8f + (v.Robot > 0.5f ? 0.2f : 0.0f);
                    s = hp.Run(s); s = hp2.Run(s); s = lp.Run(s); s = ls.Run(s); s = hs.Run(s);
                    if (v.Hiss > 0) s += (float)(rnd.NextDouble() * 2 - 1) * 0.02f * v.Hiss;
                    if (v.Breath > 0)
                    {
                        // подих: тихий шум на високих частотах, що йде за гучністю голосу
                        float a = Math.Abs(s);
                        envBreath += (a - envBreath) * (a > envBreath ? 0.02f : 0.002f);
                        float nz = breathLp.Run(breathHp.Run((float)(rnd.NextDouble() * 2 - 1)));
                        s += nz * envBreath * v.Breath * 1.5f;
                    }
                    if (v.Wah > 0)
                    {
                        // авто-вау: чим голосніше, тим вища частота фільтра
                        float a = Math.Abs(s);
                        envWah += (a - envWah) * (a > envWah ? 0.01f : 0.0006f);
                        float fc = 350 + 2600 * Math.Min(1, envWah * 6);
                        float f = 2 * (float)Math.Sin(Math.PI * fc / SR);
                        float high = s - svfLow - 0.35f * svfBand;
                        svfBand += f * high; svfLow += f * svfBand;
                        s = s * (1 - v.Wah) + svfBand * v.Wah * 1.6f;
                    }
                    if (v.Crush > 0)
                    {
                        // «8-біт»: рідше беремо відліки й грубіше їх округлюємо
                        int hold = 1 + (int)(v.Crush * 11);
                        if (crushCount++ % hold == 0) crushHold = s;
                        float levels = (float)Math.Pow(2, 15 - v.Crush * 11);
                        s = (float)Math.Round(crushHold * levels) / levels;
                    }
                    if (v.Distort > 0)
                    {
                        float drive = 1 + v.Distort * 14;
                        s = (float)(Math.Tanh(s * drive) / Math.Tanh(drive)) * (0.6f + 0.4f * (1 - v.Distort));
                    }
                    if (v.Tremolo > 0) s *= 1 - v.Tremolo * 0.5f * (1 + (float)Math.Sin(2 * Math.PI * 5.5 * t));
                    chorus.Push(s + flPrev * v.Flanger * 0.6f);
                    if (v.Chorus > 0)
                    {
                        float d = (0.012f + 0.006f * (float)Math.Sin(2 * Math.PI * 0.8 * t)) * SR;
                        s = s * (1 - v.Chorus * 0.5f) + chorus.Tap(d) * v.Chorus * 0.6f;
                    }
                    if (v.Flanger > 0)
                    {
                        float d = (0.0025f + 0.002f * (float)Math.Sin(2 * Math.PI * 0.25 * t)) * SR;
                        flPrev = chorus.Tap(d);
                        s = s * 0.7f + flPrev * v.Flanger * 0.7f;
                    }
                    if (v.Echo > 0)
                    {
                        float e = echo.Tap(Math.Max(1, v.EchoMs) * SR / 1000f);
                        echo.Push(s + e * Math.Min(0.9f, v.EchoFb));
                        s += e * v.Echo;
                    }
                    else echo.Push(0);
                    if (v.Reverb > 0) s = s * (1 - v.Reverb * 0.4f) + reverb.Run(s) * v.Reverb * 1.4f;
                    if (v.Clip > 0)
                    {
                        // підсилюємо й жорстко обрізаємо: той самий «рваний» звук, що дає гучність 300% без обмежувача
                        float k = 1 + v.Clip * 4;
                        s = Math.Max(-0.85f, Math.Min(0.85f, s * k));
                    }
                    x[i] = s;
                }
            }

            // звуки саундборду
            lock (gate)
            {
                for (int p = playing.Count - 1; p >= 0; p--)
                {
                    var pl = playing[p];
                    for (int i = 0; i < n && pl.Pos < pl.Data.Length; i++)
                    {
                        x[i] += pl.Data[pl.Pos++] * pl.Vol;
                        if (pl.Loop && pl.Pos >= pl.Data.Length) pl.Pos = 0;      // повтор по колу
                    }
                    if (pl.Pos >= pl.Data.Length) playing.RemoveAt(p);
                }
            }

            // перевірка: якщо десь вийшло «не число» чи безкінечність, воно назавжди «отруїло» б фільтри,
            // і мікрофон мовчав би до перезапуску програми. Тому одразу скидаємо стан і йдемо далі.
            float chk = 0;
            for (int i = 0; i < n; i++) chk += Math.Abs(x[i]);
            if (!(chk < 1e5f))
            {
                Resets++; LastProblem = float.IsNaN(chk) ? "у звуці з'явилося «не число» (NaN)" : "звук «вибухнув» до безкінечності";
                ResetState();
                Array.Clear(x, 0, n);
            }

            bool silent = Muted || !pttOpen;
            float peakOut = 0;
            for (int i = 0; i < n; i++)
            {
                float s = silent ? 0 : x[i] * OutGain;
                if (Limiter)
                {
                    float a = Math.Abs(s) * limGain;
                    if (a > 0.89f) limGain = 0.89f / Math.Abs(s);
                    else limGain += (1 - limGain) * 0.0002f;
                    s *= limGain;
                }
                if (s > 1) s = 1; else if (s < -1) s = -1;
                float a2 = Math.Abs(s); if (a2 > peakOut) peakOut = a2;
                output[i] = (short)(s * 32767);
            }
            OutLevel = Math.Max(peakOut, OutLevel * 0.85f);

            // голос є, а на виході 3 секунди повна тиша — обробка «завмерла», скидаємо її
            if (!silent && OutGain > 0.01f && peakDsp > 0.03f && peakOut < 1e-4f)
            {
                deadMs += n * 1000 / SR;
                if (deadMs > 3000) { Resets++; LastProblem = "голос є, а на виході тиша"; ResetState(); }
            }
            else deadMs = 0;
        }
    }
}
