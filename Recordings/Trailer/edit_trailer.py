"""
Trailer editor (ffmpeg): cuts the recorded clips, joins them with crossfades, lays the title cards over them,
adds the end card and the music. Run: python edit_trailer.py <titles folder> [en|pt|both]
Clips: this folder (Recordings/Trailer). Output: trailer_<lang>.mp4 here.
"""
import os, subprocess, sys
import imageio_ffmpeg

FF = imageio_ffmpeg.get_ffmpeg_exe()
HERE = os.path.dirname(os.path.abspath(__file__))
TITLES = sys.argv[1]
LANGS = ["en", "pt"] if len(sys.argv) < 3 or sys.argv[2] == "both" else [sys.argv[2]]
MUSIC = os.path.join(HERE, "..", "..", "Assets", "OST", "Crown of Glass.mp3")
MUSIC_START = 22.0          # where in the track the trailer starts (the build-up lands on the battles)
XF = 0.5                    # crossfade between shots (seconds); 0 = hard cut

# (clip, start in the clip, length, crossfade INTO this shot)
SHOTS = [
    ("k_canal.mp4", 0.0, 5.0, 0),
    ("k_church.mp4", 0.2, 4.2, XF),
    ("k_cort.mp4", 0.2, 4.2, XF),
    ("k_gate.mp4", 0.0, 3.8, XF),
    ("g_walk.mp4", 0.3, 4.5, XF),
    ("k_cort2.mp4", 0.0, 3.8, XF),
    ("i_air2.mp4", 0.0, 4.8, XF),
    ("i_forge.mp4", 0.0, 4.4, XF),
    ("i_rail.mp4", 0.0, 3.8, XF),
    ("i_air.mp4", 0.0, 4.5, XF),
    ("g_shop.mp4", 0.5, 4.5, XF),
    ("g_warroom.mp4", 0.0, 4.5, XF),
    ("g_codex.mp4", 0.3, 3.8, XF),
]
BATTLE = []                 # filled from battle_cuts.txt if present: "clip start length [lang]" per line (hard cuts)
END_CARD = 6.0              # seconds of logo
# title cards: (file prefix, shot index it starts on, delay into the shot, seconds on screen)
TITLES_AT = [("t1", 0, 0.8, 4.0), ("t2", 6, 0.6, 3.8), ("t3", 11, 0.4, 3.6), ("t4", "battle", 0.3, 3.0)]


def run(args):
    r = subprocess.run([FF, "-y", "-loglevel", "error"] + args, capture_output=True, text=True)
    if r.returncode != 0:
        print(r.stderr[-3000:]); sys.exit(1)


def build(lang):
    tmp = os.path.join(HERE, "_edit"); os.makedirs(tmp, exist_ok=True)
    cut_file = os.path.join(HERE, "battle_cuts.txt")
    battle = list(BATTLE)
    if os.path.exists(cut_file):
        for line in open(cut_file, encoding="utf-8"):
            p = line.split()
            if len(p) >= 3 and not line.startswith("#") and (len(p) < 4 or p[3] == lang):   # 4th column: only in that language
                battle.append((p[0], float(p[1]), float(p[2]), 0))
    shots = SHOTS + battle
    # 1. normalised pieces (same size, rate and pixel format; no audio)
    pieces = []
    for i, (clip, ss, length, _) in enumerate(shots):
        out = os.path.join(tmp, "p%02d.mp4" % i)
        loc = clip.replace(".mp4", "_%s.mp4" % lang)          # UI shots have a per-language take (g_shop_en.mp4)
        if lang != "pt" and os.path.exists(os.path.join(HERE, loc)): clip = loc
        run(["-ss", str(ss), "-t", str(length), "-i", os.path.join(HERE, clip), "-an",
             "-vf", "scale=1920:1080,fps=30,format=yuv420p,setsar=1", "-c:v", "libx264", "-crf", "16", "-preset", "fast", out])
        pieces.append(out)
    end = os.path.join(tmp, "end_%s.mp4" % lang)
    run(["-loop", "1", "-t", str(END_CARD), "-i", os.path.join(TITLES, lang + "_end.png"),
         "-vf", "scale=1920:1080,fps=30,format=yuv420p,setsar=1,fade=in:st=0:d=1.2", "-c:v", "libx264", "-crf", "16", end])
    pieces.append(end)
    lengths = [s[2] for s in shots] + [END_CARD]
    fades = [s[3] for s in shots] + [0.8]
    # 2. join: xfade where a shot asks for it, plain cut otherwise; remember when each shot starts
    inputs, fc, starts = [], [], []
    for i, p in enumerate(pieces):
        inputs += ["-i", p]
        fc.append("[%d:v]settb=AVTB,setpts=PTS-STARTPTS[s%d]" % (i, i))   # one timebase for xfade and concat
    cur, t = "[s0]", lengths[0]
    starts.append(0.0)
    for i in range(1, len(pieces)):
        f = fades[i]
        out = "[v%d]" % i
        if f > 0:
            fc.append("%s[s%d]xfade=transition=fade:duration=%.2f:offset=%.3f%s" % (cur, i, f, t - f, out))
            starts.append(t - f); t = t + lengths[i] - f
        else:
            fc.append("%s[s%d]concat=n=2:v=1:a=0%s" % (cur, i, out))
            starts.append(t); t = t + lengths[i]
        cur = out
    total = t
    battle_start = starts[len(SHOTS)] if battle else None
    # 3. titles
    n = len(pieces); k = 0
    for name, idx, delay, dur in TITLES_AT:
        if idx == "battle":
            if battle_start is None: continue
            st = battle_start + delay
        else:
            st = starts[idx] + delay
        inputs += ["-loop", "1", "-t", str(total), "-i", os.path.join(TITLES, "%s_%s.png" % (lang, name))]
        ti = n + k
        fc.append("[%d:v]format=rgba,fade=in:st=%.2f:d=0.6:alpha=1,fade=out:st=%.2f:d=0.6:alpha=1[t%d]" % (ti, st, st + dur - 0.6, k))
        fc.append("%s[t%d]overlay=0:0:enable='between(t,%.2f,%.2f)'[o%d]" % (cur, k, st, st + dur, k))
        cur = "[o%d]" % k; k += 1
    fc.append("%sfade=in:st=0:d=1.0[vout]" % cur)
    # 4. music
    mi = n + k
    inputs += ["-ss", str(MUSIC_START), "-i", MUSIC]
    fc.append("[%d:a]atrim=0:%.2f,afade=in:st=0:d=1.5,afade=out:st=%.2f:d=3.5,volume=0.95[aout]" % (mi, total, total - 3.5))
    out = os.path.join(HERE, "trailer_%s.mp4" % lang)
    run(inputs + ["-filter_complex", ";".join(fc), "-map", "[vout]", "-map", "[aout]", "-t", "%.2f" % total,
                  "-c:v", "libx264", "-crf", "18", "-preset", "medium", "-pix_fmt", "yuv420p",
                  "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", out])
    print("%s  %.1fs" % (out, total))


for lang in LANGS: build(lang)
