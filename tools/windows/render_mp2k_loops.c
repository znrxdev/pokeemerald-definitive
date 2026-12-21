/* SPDX-License-Identifier: GPL-3.0-or-later */
#include <stdio.h>

/* Build with the pinned local renderer to observe its per-track GOTO counters. */
#include "mp2k/mp2k.c"

enum { SAMPLE_RATE = 44100, MAX_RENDER_SECONDS = 360, MP2K_FRAME_SAMPLES = 740 };

static uint32_t read_offset(const unsigned char *p)
{
    return p[0] | ((uint32_t)p[1] << 8) | ((uint32_t)p[2] << 16) | ((uint32_t)p[3] << 24);
}

static bool render(Mp2kPlayer *player, FILE *out, int tracks)
{
    long markers[3] = { -1, -1, -1 };
    int completed = 0;
    for (long frame = 0; frame < (long)SAMPLE_RATE * MAX_RENDER_SECONDS; ++frame) {
        int16_t stereo[2];
        if (!mp2k_render(player, stereo, 2)) return false;
        int loops = song_loops(player);
        if (loops != completed) {
            if (loops != completed + 1) return false;
            for (int track = 0; track < tracks; ++track)
                if (player->trk[track].loops != loops) return false;
            markers[completed++] = frame;
            if (completed == 3) break;
        }
        if (loops < 2 && fwrite(stereo, sizeof stereo, 1, out) != 1) return false;
    }

    if (completed != 3 || markers[0] <= 0 || markers[1] <= markers[0] || markers[2] <= markers[1])
        return false;
    /* Tempo quantization permits a one-sequencer-frame difference across repeats. */
    if (labs((markers[2] - markers[1]) - (markers[1] - markers[0])) > MP2K_FRAME_SAMPLES)
        return false;
    printf("%ld %ld %ld\n", markers[0], markers[1], markers[2]);
    return true;
}

int main(int argc, char **argv)
{
    if (argc != 5 && argc != 6) return 1;
    int song = atoi(argv[2]);
    int tracks = atoi(argv[3]);
    if (song < 0 || tracks < 1 || tracks > MP2K_MAX_TRACKS) return 1;

    FILE *in = fopen(argv[1], "rb");
    if (!in) return 2;
    if (fseek(in, 0, SEEK_END) != 0) return 2;
    long size = ftell(in);
    if (size < 16 || (unsigned long)song >= (unsigned long)size / 4) return 2;
    unsigned char *source = malloc((size_t)size);
    if (!source) return 2;
    rewind(in);
    size_t read = fread(source, 1, (size_t)size, in);
    fclose(in);
    if (read != (size_t)size) return 2;

    Mp2kConfig config = { source, (uint32_t)size, read_offset(source + song * 4), SAMPLE_RATE, 0, 0 };
    Mp2kPlayer *player = mp2k_new(&config);
    if (!player || mp2k_n_tracks(player) != tracks) {
        fprintf(stderr, "Unexpected sequence track count: %d (expected %d).\n", player ? mp2k_n_tracks(player) : 0, tracks);
        return 3;
    }
    FILE *out = fopen(argv[4], "wb");
    if (!out) return 2;
    bool rendered;
    if (argc == 6) {
        int ticks = atoi(argv[5]);
        if (ticks < 1 || ticks > 60 * MAX_RENDER_SECONDS) return 1;
        int frames = (int)((long)SAMPLE_RATE * ticks / 60);
        int16_t stereo[2];
        rendered = true;
        for (int frame = 0; frame < frames && rendered; ++frame) {
            /* The renderer writes silence beyond FINE and returns false when it ends. */
            mp2k_render(player, stereo, 2);
            rendered = song_loops(player) == 0 && fwrite(stereo, sizeof stereo, 1, out) == 1;
        }
        printf("%d 0 0\n", frames);
    } else {
        rendered = render(player, out, tracks);
    }
    int close_error = fclose(out);
    mp2k_delete(player);
    free(source);
    if (!rendered || close_error) {
        fputs("Could not verify synchronized loop boundaries.\n", stderr);
        return 3;
    }
    return 0;
}
