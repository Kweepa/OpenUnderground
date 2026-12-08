
public class ComObjProps
{
   private ComObjProps(Stream stream)
   {
      height = stream.GetByte();
      massStuff = stream.GetUShort();
      flags = stream.GetByte();
      // the only thing worth more than 255 is the Lotus Esprit!
      monetaryValue = (byte) stream.GetUShort();
      qualityClass = stream.GetByte();
      otherFlags = stream.GetByte();
      resistances = stream.GetByte();
      unknown = stream.GetByte();
      qualityType = stream.GetByte();
   }

   public static ComObjProps[] GetAllProps(string filename)
   {
      Stream stream = new Stream(filename);
      stream.Seek(2); // skip wee header
      int numProps = (stream.GetLength() - 2) / 11;
      ComObjProps[] props = new ComObjProps[numProps];
      for (int i = 0; i < numProps; ++i)
      {
         props[i] = new ComObjProps(stream);
      }
      
#if false
      string s = "i height mass flags value qclass flags2 resist unk qtype type\n";
      for (int i = 0; i < numProps; ++i)
      {
          ComObjProps p = props[i];
          s += $"{i:000} {p.height:x2} {p.massStuff:x4} {p.flags:x2} {p.monetaryValue:x2} {p.qualityClass:x2}" +
               $" {p.otherFlags:x2} {p.resistances:x2} {p.unknown:x2} {p.qualityType:x2} // {(EObjectType)i}\n";
      }
      System.IO.File.WriteAllText("comobjflags.txt", s);
#endif

      // The urn is not takeable in the original, but players have long used it as a container: kept.
      props[(int)EObjectType.Urn].keptTakeable = true;

      return props;
   }

   public readonly byte height;
   public readonly ushort massStuff;
   private readonly byte flags;
   private bool keptTakeable;
   public readonly byte monetaryValue;
   public readonly byte qualityClass;
   private readonly byte otherFlags;
   /// <summary>
   /// The kinds of damage this type of object is immune to, in the bits of <see cref="Resistance"/>:
   /// byte 8, which the original's damage filter reads (UW.EXE 0x25ec4).
   /// </summary>
   public readonly byte resistances;
   private readonly byte unknown;
   public readonly byte qualityType;

   /// <summary>
   /// Which six words of block 5 describe the condition of this type in its look, broken to new: byte 10 bits 0-3,
   /// the words being block 5 strings 6 * this to 6 * this + 5 (UW.EXE 0x7ba10 (LookAt, LOOK.C)). 15 is a set of
   /// six empty strings, the type having no such word.
   /// </summary>
   public int qualityWords => qualityType & 15;
   public const int NoQualityWords = 15;

   /// <summary>
   /// Whether the player can take the object from the world: bit 5 of byte 7, the bit the original's
   /// pick-up reads (UW.EXE 0x269ba (pick_3d, INTERACT.C)). Bit 5 of byte 3 only says whether the item
   /// fits an inventory slot (ItemFitsSlot, INVPANEL.C); the two differ on the urn, the orb, the
   /// campfire, the fountain and the cauldron, which the original never lets the player take. The urn
   /// stays takeable: players have long carried it as a container.
   /// </summary>
   public bool isPortable => (otherFlags & (1 << 5)) != 0 || keptTakeable;
   public bool canBeOwned => (otherFlags & (1 << 7)) != 0;
   /// <summary>
   /// One of the eight talismans (nine types, the taper lit and unlit): fate 10, byte 7 bits 1-4, which the
   /// original's look tests before describing one by its own text (UW.EXE 0x7c6d3 (talisman_desc, LOOK.C)).
   /// </summary>
   public bool isTalisman => ((otherFlags >> 1) & 15) == 10;
   public bool stackable => (flags & (1 << 6)) == 0;
   public bool floats => (unknown >> 2) == 15;
   public bool canOpenDoors => (unknown & (1 << 2)) != 0;
   public bool canBeSummoned => (unknown & (1 << 2)) == 0;

   /// <summary>
   /// Bits 2-5 of byte 9, what the original weighs an object by when it would clear it away: above
   /// the threshold it is kept (UW.EXE 0x29ae6). Of the creature types, 29 have 8, the skeleton 10,
   /// 30 have 13 and 4 have 15.
   /// </summary>
   public int keepValue => (unknown >> 2) & 15;
}
