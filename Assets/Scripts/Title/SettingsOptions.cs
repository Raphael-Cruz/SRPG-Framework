using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The game's settings, as data: categories of options (sliders, check boxes, choices) with their texts and what
/// they read / change (GameSettings, QualitySettings, the language). The title screen and battle Settings screen
/// (Title.SettingsMenu) and the in-game menu's SYSTEM tab (InGameMenu.UI.SystemPanelUI) all show THIS list, so an
/// option added here shows up everywhere.
/// </summary>
public static class SettingsOptions
{
    public enum Kind { Slider, Toggle, Choice, Header }

    public class Option
    {
        public Kind kind;
        public LocalizedText label, desc;
        public Func<float> getF; public Action<float> setF;
        public Func<bool> getB; public Action<bool> setB;
        public Func<int> getI; public Action<int> setI; public Func<string[]> options;
    }

    public class Category
    {
        public LocalizedText name;
        public readonly List<Option> options = new List<Option>();
    }

    static LocalizedText T(string en, string pt) => new LocalizedText(en, pt);
    static Option Header(LocalizedText l) => new Option { kind = Kind.Header, label = l, desc = new LocalizedText("", "") };
    static Option Slider(LocalizedText l, LocalizedText d, Func<float> g, Action<float> s) => new Option { kind = Kind.Slider, label = l, desc = d, getF = g, setF = s };
    static Option Toggle(LocalizedText l, LocalizedText d, Func<bool> g, Action<bool> s) => new Option { kind = Kind.Toggle, label = l, desc = d, getB = g, setB = s };
    static Option Choice(LocalizedText l, LocalizedText d, Func<string[]> o, Func<int> g, Action<int> s) => new Option { kind = Kind.Choice, label = l, desc = d, options = o, getI = g, setI = s };

    /// <summary>Every category, in menu order.</summary>
    public static List<Category> All()
    {
        var gameplay = new Category { name = T("GAMEPLAY", "JOGABILIDADE") };
        gameplay.options.Add(Header(T("DISPLAY", "EXIBIÇÃO")));
        gameplay.options.Add(Toggle(T("Subtitles", "Legendas"), T("Show subtitles during dialogue and cutscenes.", "Mostra legendas nos diálogos e cenas."), () => GameSettings.Subtitles, b => GameSettings.Subtitles = b));
        gameplay.options.Add(Toggle(T("Show Damage Numbers", "Mostrar Números de Dano"), T("Show the damage dealt above the units in battle.", "Mostra o dano causado acima das unidades em batalha."), () => GameSettings.ShowDamageNumbers, b => GameSettings.ShowDamageNumbers = b));
        gameplay.options.Add(Toggle(T("Minimap", "Minimapa"), T("Show the map of the place in the top corner while exploring, with where to go next.", "Mostra o mapa do lugar no canto superior durante a exploração, com o próximo destino."), () => GameSettings.Minimap, b => GameSettings.Minimap = b));
        gameplay.options.Add(Choice(T("Text Speed", "Velocidade do Texto"), T("How fast dialogue text appears.", "A velocidade com que o texto dos diálogos aparece."),
            () => new[] { T("Slow", "Lenta").Current, T("Normal", "Normal").Current, T("Fast", "Rápida").Current }, () => GameSettings.TextSpeed, i => GameSettings.TextSpeed = i));

        var audio = new Category { name = T("AUDIO", "ÁUDIO") };
        audio.options.Add(Header(T("VOLUME", "VOLUME")));
        audio.options.Add(Slider(T("Master Volume", "Volume Geral"), T("Adjust the overall volume of the game.", "Ajusta o volume geral do jogo."), () => GameSettings.MasterVolume, f => GameSettings.MasterVolume = f));
        audio.options.Add(Slider(T("Music Volume", "Volume da Música"), T("Adjust the game's music volume.", "Ajusta o volume da música do jogo."), () => GameSettings.MusicVolume, f => GameSettings.MusicVolume = f));
        audio.options.Add(Slider(T("SFX Volume", "Volume dos Efeitos"), T("Adjust the volume of sound effects.", "Ajusta o volume dos efeitos sonoros."), () => GameSettings.SfxVolume, f => GameSettings.SfxVolume = f));
        audio.options.Add(Slider(T("Ambience Volume", "Volume do Ambiente"), T("Adjust the volume of ambient sounds.", "Ajusta o volume dos sons de ambiente."), () => GameSettings.AmbienceVolume, f => GameSettings.AmbienceVolume = f));
        audio.options.Add(Header(T("OPTIONS", "OPÇÕES")));
        audio.options.Add(Toggle(T("Mute on Focus Loss", "Silenciar Fora de Foco"), T("Mute the game when its window is not focused.", "Silencia o jogo quando a janela não está em foco."), () => GameSettings.MuteOnFocusLoss, b => GameSettings.MuteOnFocusLoss = b));
        audio.options.Add(Toggle(T("Subtitles", "Legendas"), T("Show subtitles during dialogue and cutscenes.", "Mostra legendas nos diálogos e cenas."), () => GameSettings.Subtitles, b => GameSettings.Subtitles = b));
        audio.options.Add(Toggle(T("Show Damage Numbers", "Mostrar Números de Dano"), T("Show the damage dealt above the units in battle.", "Mostra o dano causado acima das unidades em batalha."), () => GameSettings.ShowDamageNumbers, b => GameSettings.ShowDamageNumbers = b));

        var video = new Category { name = T("VIDEO", "VÍDEO") };
        video.options.Add(Header(T("DISPLAY", "TELA")));
        video.options.Add(Toggle(T("Fullscreen", "Tela Cheia"), T("Play in fullscreen or in a window.", "Joga em tela cheia ou em janela."), () => GameSettings.Fullscreen, b => GameSettings.Fullscreen = b));
        video.options.Add(Choice(T("Resolution", "Resolução"), T("Screen resolution. Stop on one to try it; keep it or it goes back by itself.", "Resolução da tela. Pare numa para testar; mantenha ou ela volta sozinha."),
            ResolutionSettings.Names, ResolutionSettings.Current, ResolutionSettings.Choose));
        video.options.Add(Toggle(T("V-Sync", "Sincronia Vertical"), T("Lock the frame rate to the monitor to avoid tearing.", "Trava a taxa de quadros no monitor para evitar cortes na imagem."), () => GameSettings.VSync, b => GameSettings.VSync = b));
        video.options.Add(Header(T("GRAPHICS", "GRÁFICOS")));
        video.options.Add(Choice(T("Quality", "Qualidade"), T("Graphics preset: Low for older computers (lighter shadows, lower resolution), High for the full look.", "Predefinição gráfica: Baixa para computadores mais fracos (sombras mais leves, resolução menor), Alta para o visual completo."),
            () => new[] { T("Low", "Baixa").Current, T("Medium", "Média").Current, T("High", "Alta").Current }, () => GameSettings.Quality, i => GameSettings.Quality = i));

        var controls = new Category { name = T("CONTROLS", "CONTROLES") };
        controls.options.Add(Header(T("BATTLE CAMERA", "CÂMERA DE BATALHA")));
        controls.options.Add(Slider(T("Camera Sensitivity", "Sensibilidade da Câmera"), T("How fast the battle camera turns and tilts.", "A velocidade com que a câmera da batalha gira e inclina."), () => GameSettings.CameraSensitivity, f => GameSettings.CameraSensitivity = f));
        controls.options.Add(Toggle(T("Invert Y Axis", "Inverter Eixo Y"), T("Invert the battle camera tilt (Up / Down).", "Inverte a inclinação da câmera da batalha (Cima / Baixo)."), () => GameSettings.InvertY, b => GameSettings.InvertY = b));

        var lang = new Category { name = T("LANGUAGE", "IDIOMA") };
        lang.options.Add(Header(T("LANGUAGE", "IDIOMA")));
        lang.options.Add(Choice(T("Language", "Idioma"), T("Language of the texts and subtitles.", "Idioma dos textos e legendas."),
            () => new[] { "English", "Português" }, () => (int)LocalizationManager.CurrentLanguage, i => LocalizationManager.SetLanguage((GameLanguage)i)));

        return new List<Category> { gameplay, audio, video, controls, lang };
    }

    // ------------------------------------------------------------------ resolutions

    static Resolution[] UniqueResolutions() =>
        Screen.resolutions.GroupBy(r => (r.width, r.height)).Select(g => g.Last()).OrderBy(r => r.width * r.height).ToArray();
    public static string[] Resolutions() { var r = UniqueResolutions(); return r.Length == 0 ? new[] { Screen.width + " x " + Screen.height } : r.Select(x => x.width + " x " + x.height).ToArray(); }
    public static int CurrentResolution()
    {
        var r = UniqueResolutions();
        for (int i = 0; i < r.Length; i++) if (r[i].width == Screen.width && r[i].height == Screen.height) return i;
        return Mathf.Max(0, r.Length - 1);
    }
    public static void SetResolution(int i)
    {
        var r = UniqueResolutions();
        if (i < 0 || i >= r.Length) return;
        Screen.SetResolution(r[i].width, r[i].height, Screen.fullScreenMode);
    }
}
