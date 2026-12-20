using System;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine.InputSystem;
using UnityEngine.Video;
using Debug = UnityEngine.Debug;

// TODO: something about the music. original just kept whatever was playing, playing :|

public struct LargePageHeader
{
    public int numPages;
    public int numRecords;
    public int width;
    public int height;
    public int numFrames;
}

public struct LargePageDescriptor
{
    public int firstRecord;
    public int numRecords;
    public int numBytes; // excluding header
}

public enum CutEventType
{
    Fade,
    Cut,
    Frame,
    Sound,
    Vol,
    Voc,
    Pause,
    Block,
    Sub,
    NewSub,
    Jump,
    Blur,
    PressA,
    End
}

public enum CutEventOption
{
    None,
    Loop,
    MatchVoc
}

public class CutEvent
{
    public static CutEvent FromString(string evt)
    {
        string[] bits = evt.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (bits.Length >= 3)
        {
            float value = 0;
            string cutName = "";
            if (float.TryParse(bits[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float time))
            {
                if (CutEventType.TryParse(bits[1], true, out CutEventType type))
                {
                    bool gotValue;
                    if (type == CutEventType.Fade)
                    {
                        value = bits[2] == "out" ? 0.0f : 1.0f;
                        gotValue = true;
                    }
                    else if (type == CutEventType.Cut && bits[2].StartsWith("cs"))
                    {
                        cutName = bits[2];
                        gotValue = true;
                    }
                    else
                    {
                        gotValue = float.TryParse(bits[2], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
                    }

                    if (gotValue)
                    {
                        CutEvent e = new CutEvent();
                        e.time = time;
                        e.type = type;
                        e.value = value;
                        if (bits.Length > 3)
                        {
                            CutEventOption.TryParse(bits[3], true, out e.option);
                        }
                        e.cutName = cutName;
                        return e;
                    }
                }
            }
        }
        
        return null;
    }
    public float time;
    public CutEventType type;
    public float value;
    public CutEventOption option;
    public string cutName;
}

// Every type now shows its picture whole at the original's 4:3, with black bands (CutscenePlayer.OnGUI()), so
// Spill and Fill draw alike; they were the screen's width at 80:54 from the top, and the whole screen.
public enum CutsceneFitType
{
    Spill,
    Fill,
    // the part of the frame inside the original's view window, cut out by ReadCutsFile()
    Corner
}

public class CutscenePlayer : MonoBehaviour
{
    private List<CutEvent> events;
    private int eventIndex;

    [Tooltip("the NNN in csNNN")]
    public int sceneIndex;
    [Tooltip("how quickly to play back")]
    public float frameDuration = 0.1667f; // 5 on the credits, grave and window cutscenes
    [Tooltip("font for subtitles")]
    public Font font;
    [Tooltip("how to fit the cutscene to the play window")]
    public CutsceneFitType fitType = CutsceneFitType.Spill;
    [Tooltip("Corner only: the rows of the frame below the view window. The death's frames sit two rows higher than the others")]
    public int cornerBottom = 3; // 5 on the death cutscene
    [Tooltip("whether to play to the end or stop a couple of frames before")]
    public bool playAllFrames;
    [Tooltip("if frameNum event issued, just show this frame. mainly for windows and gravestones")]
    public int fixedFrame;

    /// <summary>Prompt glyph while waiting for advance (shown for gamepad).</summary>
    public Texture2D aButton;

    private Texture2D[] outputImages;
    
    private byte[] dstImage;

    private AudioClip audioClip;
    [Tooltip("component to use to play back dialog")]
    public AudioSource audioSource;
    [Tooltip("override dialog clips")]
    public AudioClip[] voiceClips;
    [Tooltip("subtitle overrides to match the dialog clips")]
    public string[] voiceSubs;

    [Tooltip("component to use to play back sound effects")]
    public AudioSource soundSource;
    [Tooltip("sound effects")]
    public AudioClip[] soundClips;
    
    [Tooltip("Audio clip to play during cup of wonder cutscene")]
    public AudioClip cupOfWonderClip;

    [Tooltip("exposed playback time (so you can jump ahead")]
    public float cutsceneTime;
    [Tooltip("exposed frame number (so you can select a frame to show")]
    public int frameNum;
    [Tooltip("show some debug info when playing back")]
    public bool debugShowFrames;

    // Start stopped the clock and the controls, and nothing has given them back yet.
    private bool holdsTime;

    /// <summary>
    /// The two death cutscenes, the rebirth by the silver tree (402) and the death without it (403): they play a film in
    /// place of their frames, StreamingAssets/Cutscenes/cs402.webm and cs403.webm.
    /// </summary>
    /// <remarks>
    /// A choice of the user's (8 December 2026), after a player's suggestion on itch: the original's 320 x 200 frames
    /// looked grainy and dated beside the 3D world. The films are the same picture redrawn in 3D at 1848 x 1440 - the
    /// size, place, brightness and timing of every skull, the tree's growth and the eyes' flashes measured frame by
    /// frame on the original's frames - with the remake's silver tree and Ruslan Gadzhiev's skull (CC BY 4.0,
    /// StreamingAssets/Cutscenes/skull.txt). A film rather than a scene drawn live: the picture never changes, so a
    /// film shows it the same on every machine at no cost. The cutscene's script still gives the fades and the end,
    /// on the film's own clock. Without its file the frames play.
    /// </remarks>
    private bool IsDeath => sceneIndex is 402 or 403;
    private VideoPlayer film;
    private RenderTexture filmTexture;
    private bool filmStarted;
    private float filmWait;

    private void ReleaseTime()
    {
        if (holdsTime)
        {
            holdsTime = false;
            Time.timeScale = 1.0f;
            PlayerObject.DisableControls(EControlMask.Cutscene, false);
        }
    }

    /// <summary>
    /// A cutscene destroyed from outside, before its End event, gives back the clock and the
    /// controls too; without this the game stayed frozen behind it.
    /// </summary>
    private void OnDestroy()
    {
        ReleaseTime();
        StopFilm();
        DestroyFrames();
        frameCanvas.Release();
        if (sceneIndex is 13 or 14 or 15)
        {
            // The vision is over, at its end or cut short: the music starts again.
            Music.VisionOver();
        }
    }

    public void Start()
    {
        events = new List<CutEvent>();
        string[] lines = File.ReadAllLines(Path.Combine(Application.streamingAssetsPath, $"Cutscenes/cs{sceneIndex:D3}.txt"));
        foreach (string line in lines)
        {
            CutEvent e = CutEvent.FromString(line);
            if (e != null)
            {
                events.Add(e);
            }
        }

        eventIndex = 0;

        if (IsDeath)
        {
            StartFilm();
        }

        PlayerObject.DisableControls(EControlMask.Cutscene, true);
        Time.timeScale = 0.0f;
        holdsTime = true;
        
        // Handle cup of wonder cutscenes (the incense visions, played by Incense.TryBurn())
        if (sceneIndex is 13 or 14 or 15)
        {
            // Silence the music until the vision is over (OnDestroy)
            Music.Vision();
            
            Utils.PlayClip2d(cupOfWonderClip);
        }
    }

    private float frameTime;

    private float fadeSpeed;
    private float fadeAlpha;
    private float pauseTime;
    private bool loopCut;
    private float matchVocTime;
    private bool stopLoop;
    private int stringBlock;
    private int subtitleIndex;
    private float subtitleTime;
    private bool blur;
    private bool subtitleOverride;
    private bool waitForA;

    /// <summary>True while the cutscene stands still until A, a left click or Escape lets it go on.</summary>
    public bool WaitingForPress => waitForA;

    /// <summary>
    /// Goes straight to the start of the next scene, which is the next fade in, or to the end when there
    /// is none.
    /// </summary>
    /// <remarks>
    /// The events skipped are not played - no voice, sound, subtitle or picture of the scene left
    /// behind - except the three that set something later events go on reading: the string block the
    /// subtitles come from, the blur and the voice volume. The voice and the sound playing are stopped.
    /// </remarks>
    public void SkipToNextScene()
    {
        if (events == null)
        {
            return;
        }

        int target = -1;
        for (int i = eventIndex; i < events.Count; ++i)
        {
            CutEvent e = events[i];
            if ((e.type == CutEventType.Fade && e.value == 1) || e.type == CutEventType.End)
            {
                target = i;
                break;
            }
        }
        if (target < 0)
        {
            return;
        }

        for (int i = eventIndex; i < target; ++i)
        {
            CutEvent e = events[i];
            switch (e.type)
            {
            case CutEventType.Block:
                stringBlock = (int)e.value;
                break;
            case CutEventType.Blur:
                blur = e.value > 0;
                break;
            case CutEventType.Vol:
                audioSource.volume = e.value;
                break;
            }
        }

        eventIndex = target;
        cutsceneTime = events[target].time;
        audioSource.Stop();
        if (soundSource != null)
        {
            soundSource.Stop();
        }
        subtitleTime = 0.0f;
        pauseTime = 0.0f;
        matchVocTime = 0.0f;
        stopLoop = false;
        waitForA = false;
    }
    
    // The cutscenes Escape or Start leaves: the two story scenes of level 7 (cs002, cs003) and the
    // dreams of sleep (cs030-cs041). Whoever plays one waits for it to be gone, so leaving early is
    // safe. The title menu's are left from Logos and FrontEnd.
    private bool EscapeLeaves => sceneIndex is 2 or 3 or (>= 30 and <= 41);

    public void Update()
    {
        if (EscapeLeaves && (GameInput.EscapePressedThisFrame()
                             || (GameInput.CurrentGamepad?.startButton.wasPressedThisFrame ?? false)))
        {
            // OnDestroy() gives back the clock and the controls at the end of the frame, so the same press
            // does not open the save menu as well.
            Destroy(gameObject);
            enabled = false;
            return;
        }

        float deltaTime = Time.unscaledDeltaTime;
        deltaTime = Mathf.Min(deltaTime, 0.025f); // Clamp to 1/40th second max
        // pressing the button to select certain cutscenes (e.g., credits) soaked up all the fade in!
        // Not the death's: it is the price of dying, and plays whole at its own pace (the user's choice, 8 December 2026).
        if (!IsDeath && cutsceneTime > 0.5f && ((GameInput.CurrentGamepad?.bButton.isPressed ?? false)
                                                || (GameInput.CurrentMouse?.rightButton.isPressed ?? false)))
        {
            deltaTime *= 10.0f;
        }

        if (film != null)
        {
            if (film.isPlaying)
            {
                // the film's clock leads, so the script's fades and end fall where the film has them
                deltaTime = Mathf.Max(0.0f, (float)film.time - cutsceneTime);
            }
            else if (!filmStarted)
            {
                // the clock waits for the film to be ready, a few frames; if it never is, the frames play
                deltaTime = 0.0f;
                filmWait += Time.unscaledDeltaTime;
                if (filmWait > 3.0f)
                {
                    Debug.LogWarning($"CutscenePlayer: the film of cutscene {sceneIndex} was not ready in 3 s; the frames play");
                    StopFilm();
                }
            }
        }

        if (waitForA)
        {
            if ((GameInput.CurrentGamepad?.aButton.wasReleasedThisFrame ?? false)
                || (GameInput.CurrentMouse?.leftButton.wasReleasedThisFrame ?? false)
                || GameInput.EscapePressedThisFrame())
            {
                waitForA = false;
            }
            else
            {
                deltaTime = 0.0f;
            }
        }

        while (eventIndex < events.Count && events[eventIndex].time <= cutsceneTime)
        {
            CutEvent e = events[eventIndex];
            switch (e.type)
            {
            case CutEventType.Cut:
                {
                    int cutValue = (int)e.value;
                    string cutName = e.cutName.StartsWith("cs") ? e.cutName : $"cs{sceneIndex:D3}.n{cutValue:D2}";
                    ReadCutsFile(cutName);
                    frameNum = 0;
                    frameTime = 0.0f;
                    pauseTime = 0.0f;
                    loopCut = e.option == CutEventOption.Loop;
                    stopLoop = false;
                    matchVocTime = 0.0f;
                    if (e.option == CutEventOption.MatchVoc)
                    {
                        matchVocTime = audioClip.length - 0.5f;
                    }
                }
                break;
            case CutEventType.Frame:
                frameNum = fixedFrame;
                break;
            case CutEventType.Vol:
                audioSource.volume = e.value;
                break;
            case CutEventType.Voc:
                {
                    int vocIndex = (int)e.value;
                    if (vocIndex < voiceClips.Length && voiceClips[vocIndex] != null)
                    {
                        audioClip = voiceClips[vocIndex];
                        audioSource.clip = audioClip;
                        #if false
                        audioSource.Play();
                        #endif
                    }
                    else
                    {
                        PlayVoc(vocIndex);
                    }
                }
                break;
            case CutEventType.Sound:
                soundSource.clip = soundClips[(int)e.value];
                soundSource.Play();
                break;
            case CutEventType.Fade:
                fadeSpeed = e.value == 1 ? -2.0f : 2.0f;
                fadeAlpha = e.value == 1 ? 1.0f : 0.0f;
                break;
            case CutEventType.Pause:
                pauseTime = e.value;
                break;
            case CutEventType.Block:
                stringBlock = (int)e.value;
                break;
            case CutEventType.Sub:
                subtitleIndex = (int)e.value;
                subtitleTime = 3.0f;
                if (e.option == CutEventOption.MatchVoc)
                {
                    subtitleTime = audioClip.length;
                }
                subtitleOverride = false;
                break;
            case CutEventType.NewSub:
                subtitleIndex = (int)e.value;
                subtitleTime = 3.0f;
                if (e.option == CutEventOption.MatchVoc)
                {
                    subtitleTime = audioClip.length;
                }
                subtitleOverride = true;
                break;
            case CutEventType.Jump:
                cutsceneTime += e.value;
                break;
            case CutEventType.Blur:
                blur = e.value > 0;
                break;
            case CutEventType.PressA:
                waitForA = true;
                break;
            case CutEventType.End:
                Destroy(gameObject);
                ReleaseTime();
                break;
            }

            ++eventIndex;
        }
        cutsceneTime += deltaTime;

        fadeAlpha += fadeSpeed * deltaTime;
        fadeAlpha = Math.Clamp(fadeAlpha, 0.0f, 1.0f);

        if (matchVocTime > 0.0f)
        {
            matchVocTime -= deltaTime;
            if (matchVocTime <= 0.0f)
            {
                matchVocTime = 0.0f;
                stopLoop = true;
            }
        }

        if (subtitleTime > 0.0f)
        {
            subtitleTime -= deltaTime;
            if (subtitleTime <= 0.0f)
            {
                subtitleTime = 0.0f;
            }
        }

        if (pauseTime > 0.0f)
        {
            pauseTime -= deltaTime;
        }
        else
        {
            frameTime += deltaTime;
            while (frameTime > frameDuration)
            {
                frameTime -= frameDuration;
                // note, cuts seem to have an extra couple of frames at the end, unless looped
                if (stopLoop)
                {
                    frameNum = outputImages.Length - 4;
                    stopLoop = false;
                }
                else
                {
                    if (loopCut)
                    {
                        ++frameNum;
                        frameNum %= outputImages.Length - 2;
                    }
                    else if (matchVocTime > 0.0f)
                    {
                        ++frameNum;
                        if (frameNum == outputImages.Length - 3)
                        {
                            frameNum = 1;
                        }
                    }
                    else
                    {
                        if (outputImages != null)
                        {
                            if (frameNum < outputImages.Length - (playAllFrames ? 1 : 3))
                            {
                                ++frameNum;
                            }
                        }
                        else
                        {
                            Debug.Log("No output images!");
                        }
                    }
                }
            }
        }
    }

    private void PlayVoc(int index)
    {
        byte[] data = File.ReadAllBytes(GameDataPath.Resolve(Path.Combine(GameDataPath.GetSoundPath(), $"{index:D2}.voc")));
        string header = "";
        // check header
        for (int i = 0; i < 19; i++)
        {
            header += (char)data[i];
        }
        if (header == "Creative Voice File")
        {
            if (data[0x1a] == 1) // regular sound data
            {
                int dataSize = data[0x1b] + 256 * (data[0x1c] + 256 * data[0x1d]);
                int samplingRate = data[0x1e];
                int hertz = -1000000 / (samplingRate - 256);
                int packMethod = data[0x1f];
                int numSamples = dataSize - 2;
                float[] samples = new float[numSamples];
                for (int i = 0; i < numSamples; i++)
                {
                    samples[i] = data[0x20 + i] / 256.0f - 0.5f;
                }
                audioClip = AudioClip.Create($"V{index:D2}", dataSize, 1, hertz, false);
                audioClip.SetData(samples, 0);

                audioSource.clip = audioClip;
                audioSource.Play();
            }
            else
            {
                // looks like the audio files in UU1 are all very simple, so no need to handle other block types
                Debug.Log($"Block type {data[0x1a]} not handled");
            }
        }
        else
        {
            Debug.Log("Invalid File Header " + index);
        }
    }

    void DecodeFrame(int inPtr, byte[] srcData)
    {
        // from an implementation by Underworld Adventures (hacking tools)
        int outPtr = 0;

        while (inPtr < srcData.Length)
        {
            int count = srcData[inPtr++];

            if (count == 0)
            {
                // run
                int wordCount = srcData[inPtr++];
                byte pixel = srcData[inPtr++];
                Array.Fill(dstImage, pixel, outPtr, wordCount);
                outPtr += wordCount;
            }
            else if (count < 128)
            {
                // dump
                Array.Copy(srcData, inPtr, dstImage, outPtr, count);
                inPtr += count;
                outPtr += count;
            }
            else
            {
                count &= 127;
                if (count != 0)
                {
                    // shortSkip
                    outPtr += count;
                }
                else
                {
                    // longOp
                    int wordCount = srcData[inPtr++];
                    wordCount += 256 * srcData[inPtr++];

                    if (wordCount == 0)
                    {
                        break;
                    }
                    if (wordCount >= 0x8000)
                    {
                        wordCount &= 0x7fff; // Remove sign bit.
                        if (wordCount >= 0x4000)
                        {
                            // longRun
                            wordCount &= 0x3fff; // Clear "longRun" bit
                            byte pixel = srcData[inPtr++];
                            Array.Fill(dstImage, pixel, outPtr, wordCount);
                            outPtr += wordCount;
                        }
                        else
                        {
                            // longDump
                            Array.Copy(srcData, inPtr, dstImage, outPtr, wordCount);
                            inPtr += wordCount;
                            outPtr += wordCount;
                        }
                    }
                    else
                    {
                        // longSkip
                        outPtr += wordCount;
                    }
                }
            }
        }
    }

    private int getShortAtAddress(byte[] data, long offset)
    {
        return data[offset] + 256 * data[offset + 1];
    }

    private int getIntAtAddress(byte[] data, long offset)
    {
        return data[offset] + 256 * (data[offset + 1] + 256 * (data[offset + 2] + 256 * data[offset + 3]));
    }

    /// <summary>
    /// Destroys the frames of the cut read last. Unity frees a texture made with new only when it is destroyed or a scene
    /// is loaded, so each cut kept its frames until the return to the title: the intro alone is 875 of them.
    /// </summary>
    private void DestroyFrames()
    {
        if (outputImages == null)
        {
            return;
        }

        foreach (Texture2D frame in outputImages)
        {
            if (frame != null)
            {
                Destroy(frame);
            }
        }
        outputImages = null;
    }

    private void ReadCutsFile(string cutName)
    {
        string fullPath = GameDataPath.Resolve(Path.Combine(GameDataPath.GetCutsPath(), cutName));
        byte[] cutsFile =  File.ReadAllBytes(fullPath);

        long addptr = 0;
        Palette pal = new Palette();

        int lpf = 'L' + 256 * ('P' + 256 * ('F' + 256 * ' '));
        if (getIntAtAddress(cutsFile, 0) != lpf)
        {
            Debug.Log($"File id mismatch in {cutName}");
        }
        int anim = 'A' + 256 * ('N' + 256 * ('I' + 256 * 'M'));
        if (getIntAtAddress(cutsFile, 0x10) != anim)
        {
            Debug.Log($"Content type mismatch in {cutName}");
        }

        LargePageHeader head;
        head.numPages = getShortAtAddress(cutsFile, 0x6);
        head.numRecords = getIntAtAddress(cutsFile, 0x8);
        head.width = getShortAtAddress(cutsFile, 0x14);
        head.height = getShortAtAddress(cutsFile, 0x16);
        head.numFrames = getShortAtAddress(cutsFile, 0x40);
        addptr += 256; // past header and colour cycling

        DestroyFrames();
        outputImages = new Texture2D[head.numFrames];

        // Init the buffer
        dstImage = new byte[head.width * head.height];

        // read the palette
        for (int i = 0; i < 256; ++i)
        {
            pal.colors[i].b = cutsFile[addptr++] / 255.0f;
            pal.colors[i].g = cutsFile[addptr++] / 255.0f;
            pal.colors[i].r = cutsFile[addptr++] / 255.0f;
            pal.colors[i].a = 1.0f;
            ++addptr; // skip alpha?
        }

        // read the large page descriptors
        LargePageDescriptor[] desc = new LargePageDescriptor[head.numPages];
        for (int i = 0; i < head.numPages; ++i)
        {
            desc[i].firstRecord = getShortAtAddress(cutsFile, addptr);
            desc[i].numRecords = getShortAtAddress(cutsFile, addptr + 2);
            desc[i].numBytes = getShortAtAddress(cutsFile, addptr + 4);
            addptr += 6;
        }

        for (int f = 0; f < head.numFrames; ++f)
        {
            int i = 0;
            for (; i < head.numPages; i++)
            {
                if (desc[i].firstRecord <= f && f < desc[i].firstRecord + desc[i].numRecords)
                {
                    break;
                }
            }

            // 2816 == (1 + 4 + 6) * 256
            // (header + palette + lp descs)
            addptr = 2816 + 0x10000 * i;
            long curlp = addptr;
            LargePageDescriptor curl;
            curl.firstRecord = getShortAtAddress(cutsFile, curlp + 0);
            curl.numRecords = getShortAtAddress(cutsFile, curlp + 2);
            curl.numBytes = getShortAtAddress(cutsFile, curlp + 4);
            long thepage = curlp + 8;
            int destframe = f - curl.firstRecord;

            int offset = 0;
            long pagepointer = thepage;
            for (int k = 0; k < destframe; k++)
            {
                offset += getShortAtAddress(cutsFile, pagepointer + 2 * k);
            }

            long ppointer = thepage + 2 * curl.numRecords + offset + 4;
            
            // updates to dstImage
            // note that frames can contain just the parts that change
            DecodeFrame((int)ppointer, cutsFile);

            Texture2D tex = new Texture2D(head.width, head.height);
            Color[] colors = new Color[head.width * head.height];
            int dp = 0;
            for (int y = 0; y < head.height; ++y)
            {
                int cp = head.width * (head.height - y - 1);
                for (int x = 0; x < head.width; ++x, ++dp, ++cp)
                {
                    // flip right side up
                    colors[cp] = pal.colors[dstImage[dp]];
                }
            }
            tex.SetPixels(colors);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            
            outputImages[f] = tex;

            if (fitType == CutsceneFitType.Corner)
            {
                // carefully positioned to trim off the dragons and compass
                // note that the x,y here are from the bottom left
                Color[] subColors = tex.GetPixels(150, cornerBottom, 168, 109);
                Texture2D subTex = new Texture2D(168, 109);
                subTex.SetPixels(subColors);
                subTex.wrapMode = TextureWrapMode.Clamp;
                subTex.filterMode = FilterMode.Point;
                subTex.Apply();

                Destroy(tex);
                outputImages[f] = subTex;
            }
        }
    }
    
    private static string[][] replacements =
    {
        new [] { "each attempt to sleep", "each attempt to rest" },
        new [] { "a great evil upon us", "a great evil" },
        new [] { "visitor from far", "visitor, and from far" },
        new [] { "I\u2019d suspect my brother sent thee, were he alive.", "Were he not dead, I\u2019d suspect my brother sent thee." },
        new [] { "Still, thou shalt", "No matter, thou shalt serve to" },
        new [] { "_._._._", "... " },
        new [] { "_._._.", "..." },
        new [] { "._._._", "..." },
        new [] { "piercing blue", "hard grey" },
        new [] { "^", "" },
        new [] { "comings", "coming" },
        new [] { "survive the Abyss", "survive the Stygian Abyss" },
        new [] { "thy lies", "then thy lies" },
        new [] { "until Arial\u2019s voice do I hear", "\u2019til I hear Arial\u2019s voice" },
        new [] { "deja", "d\u00e9j\u00e0" },
        new [] { "\u2019\u2019\u2019", "\u2019\u201d"},
        new [] { "``", "\u201c" },
        new [] { "\u2019\u2019", "\u201d" },
        new [] { "`", "\u2018" },
        new [] { "saved our land!", "saved our land!\u201d" },
    };

    // the frames enlarged by whole steps, one texture for all of them (UiScale.PixelArtCanvas)
    private readonly UiScale.PixelArtCanvas frameCanvas = new UiScale.PixelArtCanvas();

    /// <summary>Gets the death cutscene's film ready; it starts as soon as it is. Without the file the frames play.</summary>
    private void StartFilm()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Cutscenes", $"cs{sceneIndex:D3}.webm");
        if (!File.Exists(path))
        {
            Debug.LogWarning($"CutscenePlayer: {path} is missing; the frames play");
            return;
        }
        film = gameObject.AddComponent<VideoPlayer>();
        film.playOnAwake = false;
        film.source = VideoSource.Url;
        film.url = path;
        film.isLooping = false;
        film.audioOutputMode = VideoAudioOutputMode.None;
        film.renderMode = VideoRenderMode.RenderTexture;
        // the game's clock stands still under a cutscene
        film.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        film.skipOnDrop = true;
        film.waitForFirstFrame = true;
        film.errorReceived += (source, message) =>
        {
            Debug.LogWarning($"CutscenePlayer: the film of cutscene {sceneIndex}: {message}; the frames play");
            StopFilm();
        };
        film.prepareCompleted += source =>
        {
            if (film == null)
            {
                return;
            }
            filmTexture = new RenderTexture((int)film.width, (int)film.height, 0) { name = $"cs{sceneIndex:D3} film" };
            film.targetTexture = filmTexture;
            film.Play();
            filmStarted = true;
        };
        film.Prepare();
    }

    private void StopFilm()
    {
        if (film != null)
        {
            film.Stop();
            Destroy(film);
            film = null;
        }
        if (filmTexture != null)
        {
            filmTexture.Release();
            Destroy(filmTexture);
            filmTexture = null;
        }
    }

    /// <summary>A frame of the animation in the picture's rectangle, with the blur when it is on.</summary>
    private void DrawFrame(Texture2D t, Rect picture)
    {
        // the frame enlarged by whole steps, as the setting Pixel art says (UiScale.PixelArtTexture())
        Texture shown = UiScale.PixelArtTexture(t, picture.width, picture.height, frameCanvas);

        // display, clipped to the picture so that the blur does not spill into the bands
        GUI.BeginGroup(picture);
        {
            Rect rect = new Rect(0, 0, picture.width, picture.height);

            GUI.DrawTexture(rect, shown);
            if (blur)
            {
                // one pixel of the frame each way
                GUI.color = new Color(1.0f, 1.0f, 1.0f, 0.25f);
                float onePixelX = picture.width / t.width;
                float onePixelY = picture.height / t.height;
                rect.x = -onePixelX;
                GUI.DrawTexture(rect, shown);
                rect.x = onePixelX;
                GUI.DrawTexture(rect, shown);
                rect.x = 0.0f;
                rect.y = -onePixelY;
                GUI.DrawTexture(rect, shown);
                rect.y = onePixelY;
                GUI.DrawTexture(rect, shown);
                GUI.color = Color.white;
            }
        }
        GUI.EndGroup();
    }

    public void OnGUI()
    {
        if (outputImages == null) return;

        // on top of the compass
        GUI.depth = (int)EGUIDepth.Cutscene;

        GUIStyle style = new GUIStyle();
        style.font = font;
        style.normal.textColor = Color.white;
        style.fontSize = UiScale.Font(40);
        style.alignment = TextAnchor.MiddleCenter;
        style.wordWrap = true;

        // The whole picture at the shape it had on the original's 4:3 monitor, as large as the screen allows, black
        // round it: a 320 x 200 frame at 4:3, Corner's cut-out at its own 168 : 131. It was the screen's width at
        // 80:54, which cut the bottom on an ultrawide screen and Corner's top on a widescreen, or stretched (Fill).
        Texture2D t = outputImages[frameNum];
        Rect picture = Utils.FitOriginalPicture(t.width, t.height);
        Utils.DrawBlack();
        // the death cutscenes' films where their frames were, black while a film gets ready; the frames for every other
        if (film == null)
        {
            DrawFrame(t, picture);
        }
        else if (filmStarted && filmTexture != null)
        {
            GUI.DrawTexture(picture, filmTexture, ScaleMode.StretchToFill, false);
        }

        // fade in/out
        Utils.DrawFade(fadeAlpha);
        
        // subtitles
        if (subtitleTime > 0.0f)
        {
            string subtitle;
            if (subtitleOverride)
            {
                subtitle = StringLoader.FixUpQuotesAndErrors(voiceSubs[subtitleIndex]);
            }
            else
            {
                subtitle = StringLoader.GetString(stringBlock, subtitleIndex);

                for (int i = 0; i < replacements.Length; ++i)
                {
                    subtitle = subtitle.Replace(replacements[i][0], replacements[i][1]);
                }
            }

            // In the strip under the picture that every animation with subtitles keeps black, rows 153-199 of the
            // frame (UW/CUTS), where the original wrote them: rows 154 to 196, centred. Three lines fit there
            // down to a 1280 x 720 window, and no subtitle needs more.
            float xBorder = 0.1f * picture.width;
            float top = picture.y + picture.height * (154f / 200f);
            float bottom = picture.y + picture.height * (196f / 200f);
            GUI.Label(new Rect(picture.x + xBorder, top, picture.width - 2 * xBorder, bottom - top), subtitle, style);
        }

        if (waitForA && aButton != null && GameInput.LastActiveDevice == GameInputDevice.Gamepad)
        {
            // at the foot of the picture, as it was at the foot of the screen
            float aw = UiScale.S(48);
            float ah = UiScale.S(48);
            float yBorder = 0.05f * picture.height;
            GUI.DrawTexture(new Rect(picture.center.x - aw / 2, picture.yMax - yBorder - ah, aw, ah), PadGlyphs.Face(aButton));
        }

        if (debugShowFrames)
        {
            for (int i = 0; i < outputImages.Length - 1; ++i)
            {
                GUI.DrawTexture(new Rect(340 * (i % 6), 220 * (i / 6), 320, 200), outputImages[i]);
            }
        }
    }
}
