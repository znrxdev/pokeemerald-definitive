#ifdef PORTABLE
#ifndef MUSIC_PLAYER_H
#define MUSIC_PLAYER_H

#include "gba/types.h"
#include "sound_mixer.h"

#define PLAYER_UNLOCKED 0x68736D53
#define PLAYER_LOCKED (PLAYER_UNLOCKED + 1)

struct WaveData2
{
    u8 compressionFlags1;
    u8 compressionFlags2;
    u8 compressionFlags3;
    u8 loopFlags;
    u32 freq;
    u32 loopStart;
    u32 size;
    s8 data[];
};

struct MP2KInstrument
{
    u8 type;
    u8 drumKey;
    u8 cgbLength;
    u8 panSweep;
    union
    {
        struct WaveData *wav;
        struct MP2KInstrument *group;
        u32 *cgb3Sample;
        u32 squareNoiseConfig;
    };
    union
    {
        struct
        {
            u8 attack;
            u8 decay;
            u8 sustain;
            u8 release;
#ifdef VER_64BIT
            u8 padding[4];
#endif
        };
        u8 *keySplitTable;
    };
};

struct MP2KTrack
{
    u8 status;
    u8 wait;
    u8 patternLevel;
    u8 repeatCount;
    u8 gateTime;
    u8 key;
    u8 velocity;
    u8 runningStatus;
    s8 keyShiftCalculated;
    u8 pitchCalculated;
    s8 keyShift;
    s8 keyShiftPublic;
    s8 tune;
    u8 pitchPublic;
    s8 bend;
    u8 bendRange;
    u8 volRightCalculated;
    u8 volLeftCalculated;
    u8 vol;
    u8 volPublic;
    s8 pan;
    s8 panPublic;
    s8 modCalculated;
    u8 modDepth;
    u8 modType;
    u8 lfoSpeed;
    u8 lfoSpeedCounter;
    u8 lfoDelay;
    u8 lfoDelayCounter;
    u8 priority;
    u8 echoVolume;
    u8 echoLength;
    struct MixerSource *chan;
    struct MP2KInstrument instrument;
    u8 gap[10];
    u16 unk_3A;
    u32 ct;
    u8 *cmdPtr;
    u8 *patternStack[3];
};

struct MP2KPlayerState
{
    struct MP2KSongHeader *songHeader;
    vu32 status;
    u8 trackCount;
    u8 priority;
    u8 cmd;
    bool8 checkSongPriority;
    u32 clock;
    u8 padding[8];
    u8 *memaccArea;
    u16 tempoRawBPM;
    u16 tempoScale;
    u16 tempoInterval;
    u16 tempoCounter;
    u16 fadeInterval;
    u16 fadeCounter;
    u16 isFadeTemporary:1;
    u16 isFadeIn:1;
    u16 fadeVolume:7;
    u16 :7;
    struct MP2KTrack *tracks;
    struct MP2KInstrument *voicegroup;
    vu32 lockStatus;
    void (*nextPlayerFunc)(void *);
    void *nextPlayer;
    bool8 hasBeenRanOnce;
};

struct MP2KPlayerCtor
{
    struct MP2KPlayerState *player;
    struct MP2KTrack *tracks;
    u8 trackCount;
    u8 padding;
    bool16 checkSongPriority;
};

void clear_modM(struct MP2KPlayerState *unused, struct MP2KTrack *track);
void MP2K_event_endtie(struct MP2KPlayerState *unused, struct MP2KTrack *track);
void MP2K_event_lfos(struct MP2KPlayerState *unused, struct MP2KTrack *track);
void MP2K_event_mod(struct MP2KPlayerState *unused, struct MP2KTrack *track);

#endif // MUSIC_PLAYER_H
#endif // PORTABLE
