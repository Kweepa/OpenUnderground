#if UNITY_EDITOR_LINUX || (UNITY_STANDALONE_LINUX && !UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

/// <summary>
/// The MIDI ports on Linux: the ALSA sequencer, through libasound.so.2 called directly as winmm.dll is
/// on Windows, so nothing is built or shipped with the game. The ports listed are the ones
/// <c>aconnect -l</c> shows as writable: Munt's mt32emu-qt (<c>Munt MT-32: Standard</c>), a MIDI
/// interface with a real MT-32 behind it, or another synthesizer.
/// </summary>
/// <remarks>
/// The game opens a sequencer client of its own, <c>Unity Underground</c>, with one port that it
/// connects to the port chosen: the link shows in aconnect and qjackctl, and when the game lets go Munt
/// closes the session it opened for it. Each event is still addressed to that port, not to the
/// subscribers, so that a write fails when the synthesizer has gone away, as midiOutShortMsg does on
/// Windows, and the music player hears that the port stopped answering. The kernel never waits for a
/// slow reader, so a write would fail too on a synthesizer whose input is full (200 events): not seen,
/// the music's busiest moment filling 45 of aseqdump's, and a real MT-32's link carries what the
/// original sent it. Should it happen, the port is closed as if gone and opened again from the menu.
/// The events are written by hand: snd_seq_event_t is 28 bytes, its data at byte 16, as alsa-lib 1.2's
/// seq_event.h lays it out on x86_64.
/// </remarks>
public sealed partial class MidiOutPort
{
    private struct AlsaPort
    {
        public string Name;
        public int Client;
        public int Port;
    }

    private int alsaSourcePort;
    private int alsaDestClient;
    private int alsaDestPort;
    // One event, built in the managed array and copied into the unmanaged one for each write, under the lock.
    private readonly byte[] alsaEvent = new byte[AlsaEventSize];
    private IntPtr alsaEventBuffer;
    // The events the port took, for the log when it stops taking them.
    private int alsaSent;

    /// <summary>The writable ports of every client but the system's, in the sequencer's order.</summary>
    private static List<AlsaPort> AlsaPorts()
    {
        List<AlsaPort> ports = new List<AlsaPort>();
        IntPtr seq = IntPtr.Zero;
        IntPtr clientInfo = IntPtr.Zero;
        IntPtr portInfo = IntPtr.Zero;
        try
        {
            if (snd_seq_open(out seq, "default", SND_SEQ_OPEN_OUTPUT, 0) < 0)
            {
                seq = IntPtr.Zero;
                return ports;
            }
            int self = snd_seq_client_id(seq);
            snd_seq_client_info_malloc(out clientInfo);
            snd_seq_port_info_malloc(out portInfo);
            snd_seq_client_info_set_client(clientInfo, -1);
            while (snd_seq_query_next_client(seq, clientInfo) >= 0)
            {
                int client = snd_seq_client_info_get_client(clientInfo);
                if (client == SND_SEQ_CLIENT_SYSTEM || client == self)
                {
                    continue;
                }
                string clientName = Marshal.PtrToStringAnsi(snd_seq_client_info_get_name(clientInfo)) ?? "";
                snd_seq_port_info_set_client(portInfo, client);
                snd_seq_port_info_set_port(portInfo, -1);
                while (snd_seq_query_next_port(seq, portInfo) >= 0)
                {
                    uint caps = snd_seq_port_info_get_capability(portInfo);
                    if ((caps & CapWritable) != CapWritable || (caps & (SND_SEQ_PORT_CAP_NO_EXPORT | SND_SEQ_PORT_CAP_INACTIVE)) != 0)
                    {
                        continue;
                    }
                    string portName = Marshal.PtrToStringAnsi(snd_seq_port_info_get_name(portInfo)) ?? "";
                    ports.Add(new AlsaPort
                    {
                        // "Munt MT-32: Standard", but "Midi Through Port-0", whose port repeats its client's name
                        Name = portName.StartsWith(clientName, StringComparison.Ordinal) ? portName : clientName + ": " + portName,
                        Client = client,
                        Port = snd_seq_port_info_get_port(portInfo),
                    });
                }
            }
        }
        catch (Exception)
        {
            // no libasound: no ports
        }
        finally
        {
            if (portInfo != IntPtr.Zero)
            {
                snd_seq_port_info_free(portInfo);
            }
            if (clientInfo != IntPtr.Zero)
            {
                snd_seq_client_info_free(clientInfo);
            }
            if (seq != IntPtr.Zero)
            {
                snd_seq_close(seq);
            }
        }
        return ports;
    }

    /// <summary>
    /// Opens the port listed with this number and name: listed again, so a port that came or went since
    /// the list was read is found by its name, and one that is gone is refused.
    /// </summary>
    private static MidiOutPort AlsaOpen(int device, string name, out string error)
    {
        error = null;
        List<AlsaPort> ports = AlsaPorts();
        int index = device >= 0 && device < ports.Count && ports[device].Name == name
            ? device
            : ports.FindIndex(p => p.Name == name);
        if (index < 0)
        {
            error = "the port is no longer there";
            return null;
        }
        AlsaPort target = ports[index];
        IntPtr seq = IntPtr.Zero;
        try
        {
            int result = snd_seq_open(out seq, "default", SND_SEQ_OPEN_OUTPUT, 0);
            if (result < 0)
            {
                seq = IntPtr.Zero;
                error = $"snd_seq_open returned {result}";
                return null;
            }
            snd_seq_set_client_name(seq, "Unity Underground");
            int source = snd_seq_create_simple_port(seq, "Music", SND_SEQ_PORT_CAP_READ | SND_SEQ_PORT_CAP_SUBS_READ,
                SND_SEQ_PORT_TYPE_MIDI_GENERIC | SND_SEQ_PORT_TYPE_APPLICATION);
            if (source < 0)
            {
                error = $"snd_seq_create_simple_port returned {source}";
                return null;
            }
            // the link, for the session's sake; the music plays without it, so a refusal is not an error
            int linked = snd_seq_connect_to(seq, source, target.Client, target.Port);
            UnityEngine.Debug.Log($"MIDI: {DateTime.Now:HH:mm:ss} ALSA client {snd_seq_client_id(seq)}:{source} sends to {target.Client}:{target.Port} ({target.Name}), linked {(linked >= 0 ? "yes" : "no, " + linked)}");
            MidiOutPort port = new MidiOutPort(seq, target.Name)
            {
                alsaSourcePort = source,
                alsaDestClient = target.Client,
                alsaDestPort = target.Port,
                alsaEventBuffer = Marshal.AllocHGlobal(AlsaEventSize),
            };
            seq = IntPtr.Zero;
            return port;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
        finally
        {
            if (seq != IntPtr.Zero)
            {
                snd_seq_close(seq);
            }
        }
    }

    /// <summary>A channel message as the sequencer's event of the same kind. Called under the lock.</summary>
    private bool AlsaSend(int status, int data1, int data2)
    {
        byte type;
        switch (status & 0xF0)
        {
            case 0x80: type = SND_SEQ_EVENT_NOTEOFF; break;
            case 0x90: type = SND_SEQ_EVENT_NOTEON; break;
            case 0xA0: type = SND_SEQ_EVENT_KEYPRESS; break;
            case 0xB0: type = SND_SEQ_EVENT_CONTROLLER; break;
            case 0xC0: type = SND_SEQ_EVENT_PGMCHANGE; break;
            case 0xD0: type = SND_SEQ_EVENT_CHANPRESS; break;
            case 0xE0: type = SND_SEQ_EVENT_PITCHBEND; break;
            default: return false;
        }
        AlsaEventHeader(type, 0);
        alsaEvent[16] = (byte)(status & 0x0F);
        data1 &= 0x7F;
        data2 &= 0x7F;
        switch (type)
        {
            case SND_SEQ_EVENT_NOTEON:
            case SND_SEQ_EVENT_NOTEOFF:
            case SND_SEQ_EVENT_KEYPRESS:
                // snd_seq_ev_note_t: channel, note, velocity
                alsaEvent[17] = (byte)data1;
                alsaEvent[18] = (byte)data2;
                break;
            case SND_SEQ_EVENT_CONTROLLER:
                // snd_seq_ev_ctrl_t: channel, three unused bytes, param, value
                PutInt(20, data1);
                PutInt(24, data2);
                break;
            case SND_SEQ_EVENT_PITCHBEND:
                // centred on 0, as the sequencer has it: -8192 to 8191
                PutInt(24, (data1 | data2 << 7) - 8192);
                break;
            default:
                // program and channel pressure: the value alone
                PutInt(24, data1);
                break;
        }
        return AlsaWrite();
    }

    /// <summary>A whole System Exclusive message, F0 to F7, as one event of variable length. Called under the lock.</summary>
    private bool AlsaSendSysEx(byte[] message)
    {
        IntPtr data = Marshal.AllocHGlobal(message.Length);
        try
        {
            Marshal.Copy(message, 0, data, message.Length);
            AlsaEventHeader(SND_SEQ_EVENT_SYSEX, SND_SEQ_EVENT_LENGTH_VARIABLE);
            // snd_seq_ev_ext_t, packed: the length, then the pointer at byte 20
            PutInt(16, message.Length);
            byte[] pointer = IntPtr.Size == 8 ? BitConverter.GetBytes(data.ToInt64()) : BitConverter.GetBytes(data.ToInt32());
            Array.Copy(pointer, 0, alsaEvent, 20, pointer.Length);
            // alsa-lib copies the data with the event into the write, so it can be freed once the call returns
            return AlsaWrite();
        }
        finally
        {
            Marshal.FreeHGlobal(data);
        }
    }

    /// <summary>
    /// What midiOutReset does on Windows, then the client closed, which takes the link down: the
    /// sustain released and every note off on all sixteen channels. Called under the lock.
    /// </summary>
    private void AlsaClose()
    {
        for (int channel = 0; channel < 16; channel++)
        {
            AlsaSend(0xB0 | channel, 64, 0);
            AlsaSend(0xB0 | channel, 123, 0);
        }
        snd_seq_close(handle);
        Marshal.FreeHGlobal(alsaEventBuffer);
        alsaEventBuffer = IntPtr.Zero;
    }

    /// <summary>The event cleared and its header written: sent at once, from our port to the port chosen.</summary>
    private void AlsaEventHeader(byte type, byte flags)
    {
        Array.Clear(alsaEvent, 0, AlsaEventSize);
        alsaEvent[0] = type;
        alsaEvent[1] = flags;
        alsaEvent[3] = SND_SEQ_QUEUE_DIRECT;
        // bytes 4-11, the time, stay 0; byte 12, the source client, is filled in by the sequencer
        alsaEvent[13] = (byte)alsaSourcePort;
        alsaEvent[14] = (byte)alsaDestClient;
        alsaEvent[15] = (byte)alsaDestPort;
    }

    private void PutInt(int offset, int value)
    {
        alsaEvent[offset] = (byte)value;
        alsaEvent[offset + 1] = (byte)(value >> 8);
        alsaEvent[offset + 2] = (byte)(value >> 16);
        alsaEvent[offset + 3] = (byte)(value >> 24);
    }

    /// <summary>
    /// The event written. The first refusal goes into LastError, with the ports there are at that moment;
    /// the ones after it, such as the notes off sent to a port that has gone, add nothing.
    /// </summary>
    private bool AlsaWrite()
    {
        Marshal.Copy(alsaEvent, 0, alsaEventBuffer, AlsaEventSize);
        long result = snd_seq_event_output_direct(handle, alsaEventBuffer).ToInt64();
        if (result >= 0)
        {
            alsaSent++;
            return true;
        }
        if (LastError == null)
        {
            List<string> now = AlsaPorts().ConvertAll(p => $"{p.Name} {p.Client}:{p.Port}");
            LastError = $"at {DateTime.Now:HH:mm:ss} snd_seq_event_output_direct returned {result} after {alsaSent} events to {alsaDestClient}:{alsaDestPort};"
                + $" the ports now: {(now.Count > 0 ? string.Join(", ", now) : "none")}";
        }
        return false;
    }

    private const int AlsaEventSize = 28;
    private const int SND_SEQ_OPEN_OUTPUT = 1;
    private const int SND_SEQ_CLIENT_SYSTEM = 0;
    private const byte SND_SEQ_QUEUE_DIRECT = 253;
    private const byte SND_SEQ_EVENT_LENGTH_VARIABLE = 1 << 2;
    private const byte SND_SEQ_EVENT_NOTEON = 6;
    private const byte SND_SEQ_EVENT_NOTEOFF = 7;
    private const byte SND_SEQ_EVENT_KEYPRESS = 8;
    private const byte SND_SEQ_EVENT_CONTROLLER = 10;
    private const byte SND_SEQ_EVENT_PGMCHANGE = 11;
    private const byte SND_SEQ_EVENT_CHANPRESS = 12;
    private const byte SND_SEQ_EVENT_PITCHBEND = 13;
    private const byte SND_SEQ_EVENT_SYSEX = 130;
    private const uint SND_SEQ_PORT_CAP_READ = 1 << 0;
    private const uint SND_SEQ_PORT_CAP_WRITE = 1 << 1;
    private const uint SND_SEQ_PORT_CAP_SUBS_READ = 1 << 5;
    private const uint SND_SEQ_PORT_CAP_SUBS_WRITE = 1 << 6;
    private const uint SND_SEQ_PORT_CAP_NO_EXPORT = 1 << 7;
    private const uint SND_SEQ_PORT_CAP_INACTIVE = 1 << 8;
    private const uint CapWritable = SND_SEQ_PORT_CAP_WRITE | SND_SEQ_PORT_CAP_SUBS_WRITE;
    private const uint SND_SEQ_PORT_TYPE_MIDI_GENERIC = 1 << 1;
    private const uint SND_SEQ_PORT_TYPE_APPLICATION = 1 << 20;

    private const string Asound = "libasound.so.2";

    [DllImport(Asound)]
    private static extern int snd_seq_open(out IntPtr seq, string name, int streams, int mode);

    [DllImport(Asound)]
    private static extern int snd_seq_close(IntPtr seq);

    [DllImport(Asound)]
    private static extern int snd_seq_client_id(IntPtr seq);

    [DllImport(Asound)]
    private static extern int snd_seq_set_client_name(IntPtr seq, string name);

    [DllImport(Asound)]
    private static extern int snd_seq_create_simple_port(IntPtr seq, string name, uint caps, uint type);

    [DllImport(Asound)]
    private static extern int snd_seq_connect_to(IntPtr seq, int myPort, int destClient, int destPort);

    [DllImport(Asound)]
    private static extern IntPtr snd_seq_event_output_direct(IntPtr seq, IntPtr ev);

    [DllImport(Asound)]
    private static extern int snd_seq_client_info_malloc(out IntPtr info);

    [DllImport(Asound)]
    private static extern void snd_seq_client_info_free(IntPtr info);

    [DllImport(Asound)]
    private static extern void snd_seq_client_info_set_client(IntPtr info, int client);

    [DllImport(Asound)]
    private static extern int snd_seq_client_info_get_client(IntPtr info);

    [DllImport(Asound)]
    private static extern IntPtr snd_seq_client_info_get_name(IntPtr info);

    [DllImport(Asound)]
    private static extern int snd_seq_query_next_client(IntPtr seq, IntPtr info);

    [DllImport(Asound)]
    private static extern int snd_seq_port_info_malloc(out IntPtr info);

    [DllImport(Asound)]
    private static extern void snd_seq_port_info_free(IntPtr info);

    [DllImport(Asound)]
    private static extern void snd_seq_port_info_set_client(IntPtr info, int client);

    [DllImport(Asound)]
    private static extern void snd_seq_port_info_set_port(IntPtr info, int port);

    [DllImport(Asound)]
    private static extern int snd_seq_port_info_get_port(IntPtr info);

    [DllImport(Asound)]
    private static extern uint snd_seq_port_info_get_capability(IntPtr info);

    [DllImport(Asound)]
    private static extern IntPtr snd_seq_port_info_get_name(IntPtr info);

    [DllImport(Asound)]
    private static extern int snd_seq_query_next_port(IntPtr seq, IntPtr info);

}
#endif
