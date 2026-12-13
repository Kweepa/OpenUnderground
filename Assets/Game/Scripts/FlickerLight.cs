using UnityEngine;

public class FlickerLight : MonoBehaviour
{
    private Light cachedLight;
    private float timeToNextFlicker;
    private Vector3 homePosition;
    private bool highLight;

    // Where the light of the player's hand is while it casts shadows (mod 2310): to the left, below the eye and a
    // little ahead, as a torch is held. On the eye, as it was, its shadows fall behind what casts them and cannot be
    // seen.
    private static readonly Vector3 handOffset = new Vector3(-0.35f, -0.35f, 0.3f);

    void Start()
    {
        cachedLight = GetComponent<Light>();
        homePosition = transform.localPosition;
        // of the two, the one at the eye; the one at the feet casts no shadows
        highLight = homePosition.y > 1.0f;
        
        #if false
        Stream stream = new Stream("../Data/Shades.dat");
        byte[] bytes = stream.GetByteArray(stream.GetLength());
        string x = "";
        for (int i = 0; i < bytes.Length; ++i)
        {
            x += string.Format("{0,2:X}", bytes[i]).Replace(' ', '0') + " ";
        }
        Debug.Log(x);
        #endif
    }

    /// <summary>
    /// The light the player is currently carrying: the shoulder and hand slots, the ambient light of
    /// level 9, and the Daylight, Night Vision and Light spells, resolved together.
    /// </summary>
    /// <remarks>
    /// Pulled out of Update so that anything else needing to know how brightly lit the player is -
    /// Critter, for how far it can see them - reads the same numbers, rather than a copy that can
    /// drift away from this one.
    /// </remarks>
    public static void GetPlayerLightProps(out float lightRange, out float lightIntensity, out float lightFlicker)
    {
        lightRange = 12.0f;
        lightIntensity = 1.2f;
        lightFlicker = 1.0f;

        if (LevelLoader.sLevelLoader.loadedLevel == 9)
        {
            lightRange = 32.0f;
            lightIntensity = 3.0f;
            lightFlicker = 0.96f;
        }
        
        foreach (EInvSlot slot in LightSource.WornSlots)
        {
            UUObject obj = Inventory.sInv.invSlotContents[(int)slot];
            if (obj != null) obj.GetLightProps(ref lightRange, ref lightIntensity, ref lightFlicker);
        }

        if (Magic.sMagic != null)
        {
            if (Magic.sMagic.IsSpellActive(Magic.ESpell.Daylight) || Magic.sMagic.IsSpellActive(Magic.ESpell.NightVision))
            {
                lightRange = Mathf.Max(lightRange, 30.0f);
                lightIntensity = Mathf.Max(lightIntensity, 4.0f);
                lightFlicker = 0.97f;
            }
            else if (Magic.sMagic.IsSpellActive(Magic.ESpell.Light))
            {
                // should look like a torch
                lightRange = Mathf.Max(lightRange, 20.0f);
                lightIntensity = Mathf.Max(lightIntensity, 2.5f);
                lightFlicker = 0.96f;
            }
        }
    }

    void Update()
    {
        GetPlayerLightProps(out float lightRange, out float lightIntensity, out float lightFlicker);

        if (cachedLight != null)
        {
            if (highLight)
            {
                LightShadows shadows = DynamicLights.PlayerShadows();
                if (cachedLight.shadows != shadows)
                {
                    cachedLight.shadows = shadows;
                    DynamicLights.ShadowSettings(cachedLight);
                    transform.localPosition = shadows == LightShadows.None ? homePosition : homePosition + handOffset;
                }
            }
            cachedLight.range = lightRange;
            timeToNextFlicker -= Time.deltaTime;
            if (timeToNextFlicker < 0.0f)
            {
                // * 0.5 because there are now two lights 
                cachedLight.intensity = 0.5f * Random.Range(lightFlicker, 1.0f) * lightIntensity;
                timeToNextFlicker = Random.Range(0.02f, 0.1f);
            }
        }
    }
}
