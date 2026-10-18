#include <SDL2/SDL.h>
#include <png.h>

#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define LOGICAL_WIDTH 240
#define LOGICAL_HEIGHT 160
#define PATH_CAPACITY 1024

struct Image
{
    SDL_Texture *texture;
    int width;
    int height;
};

struct TitleAssets
{
    struct Image clouds;
    struct Image emeraldVersion;
    struct Image pokemonLogo;
    struct Image pressStart;
    struct Image rayquaza;
};

static bool FileExists(const char *path)
{
    FILE *file = fopen(path, "rb");

    if (file == NULL)
        return false;
    fclose(file);
    return true;
}

static bool JoinPath(char *destination, size_t capacity, const char *directory, const char *name)
{
    size_t length = strlen(directory);
    const char *separator = length > 0 && (directory[length - 1] == '/' || directory[length - 1] == '\\') ? "" : "/";
    int written = snprintf(destination, capacity, "%s%s%s", directory, separator, name);

    return written >= 0 && (size_t)written < capacity;
}

static bool ResolveAssetDirectory(char *destination, size_t capacity, const char *argument)
{
    char probe[PATH_CAPACITY];
    char *basePath;

    if (argument != NULL)
    {
        if (!JoinPath(probe, sizeof(probe), argument, "pokemon_logo.png") || !FileExists(probe))
            return false;
        return snprintf(destination, capacity, "%s", argument) >= 0;
    }

    if (JoinPath(probe, sizeof(probe), "graphics/title_screen", "pokemon_logo.png") && FileExists(probe))
        return snprintf(destination, capacity, "%s", "graphics/title_screen") >= 0;

    basePath = SDL_GetBasePath();
    if (basePath == NULL)
        return false;
    if (JoinPath(destination, capacity, basePath, "assets/title_screen")
     && JoinPath(probe, sizeof(probe), destination, "pokemon_logo.png")
     && FileExists(probe))
    {
        SDL_free(basePath);
        return true;
    }
    SDL_free(basePath);
    return false;
}

static bool LoadImage(SDL_Renderer *renderer, const char *assetDirectory, const char *name, struct Image *image)
{
    char path[PATH_CAPACITY];
    png_image png = {0};
    png_bytep pixels = NULL;
    SDL_Surface *surface = NULL;
    size_t pixelCount;
    uint8_t keyRed;
    uint8_t keyGreen;
    uint8_t keyBlue;
    bool success = false;

    if (!JoinPath(path, sizeof(path), assetDirectory, name))
        return false;

    png.version = PNG_IMAGE_VERSION;
    if (!png_image_begin_read_from_file(&png, path))
    {
        fprintf(stderr, "Could not read %s: %s\n", path, png.message);
        return false;
    }

    png.format = PNG_FORMAT_RGBA;
    pixels = malloc(PNG_IMAGE_SIZE(png));
    if (pixels == NULL)
        goto cleanup;
    if (!png_image_finish_read(&png, NULL, pixels, 0, NULL))
    {
        fprintf(stderr, "Could not decode %s: %s\n", path, png.message);
        goto cleanup;
    }

    keyRed = pixels[0];
    keyGreen = pixels[1];
    keyBlue = pixels[2];
    pixelCount = (size_t)png.width * png.height;
    for (size_t i = 0; i < pixelCount; i++)
    {
        uint8_t *pixel = pixels + i * 4;
        if (pixel[0] == keyRed && pixel[1] == keyGreen && pixel[2] == keyBlue)
            pixel[3] = 0;
    }

    surface = SDL_CreateRGBSurfaceWithFormatFrom(pixels,
                                                  (int)png.width,
                                                  (int)png.height,
                                                  32,
                                                  (int)png.width * 4,
                                                  SDL_PIXELFORMAT_RGBA32);
    if (surface == NULL)
        goto cleanup;

    image->texture = SDL_CreateTextureFromSurface(renderer, surface);
    if (image->texture == NULL)
        goto cleanup;
    SDL_SetTextureBlendMode(image->texture, SDL_BLENDMODE_BLEND);
    image->width = (int)png.width;
    image->height = (int)png.height;
    success = true;

cleanup:
    if (!success)
        fprintf(stderr, "Could not create texture for %s: %s\n", path, SDL_GetError());
    SDL_FreeSurface(surface);
    free(pixels);
    png_image_free(&png);
    return success;
}

static void DestroyImage(struct Image *image)
{
    SDL_DestroyTexture(image->texture);
    image->texture = NULL;
}

static bool LoadTitleAssets(SDL_Renderer *renderer, const char *directory, struct TitleAssets *assets)
{
    return LoadImage(renderer, directory, "clouds.png", &assets->clouds)
        && LoadImage(renderer, directory, "emerald_version.png", &assets->emeraldVersion)
        && LoadImage(renderer, directory, "pokemon_logo.png", &assets->pokemonLogo)
        && LoadImage(renderer, directory, "press_start.png", &assets->pressStart)
        && LoadImage(renderer, directory, "rayquaza.png", &assets->rayquaza);
}

static void DestroyTitleAssets(struct TitleAssets *assets)
{
    DestroyImage(&assets->clouds);
    DestroyImage(&assets->emeraldVersion);
    DestroyImage(&assets->pokemonLogo);
    DestroyImage(&assets->pressStart);
    DestroyImage(&assets->rayquaza);
}

static void DrawImage(SDL_Renderer *renderer, const struct Image *image, int x, int y)
{
    SDL_Rect destination = {x, y, image->width, image->height};
    SDL_RenderCopy(renderer, image->texture, NULL, &destination);
}

static void RenderTitle(SDL_Renderer *renderer,
                        const struct TitleAssets *assets,
                        int rayquazaX,
                        int rayquazaY,
                        bool inputConfirmed,
                        bool showPrompt)
{
    SDL_SetRenderDrawColor(renderer, inputConfirmed ? 0x05 : 0x02, inputConfirmed ? 0x38 : 0x20, 0x28, 0xff);
    SDL_RenderClear(renderer);

    DrawImage(renderer, &assets->clouds, -8, 60);
    DrawImage(renderer, &assets->clouds, 120, 72);
    DrawImage(renderer, &assets->rayquaza, rayquazaX, rayquazaY);
    DrawImage(renderer, &assets->pokemonLogo, -8, 5);
    DrawImage(renderer, &assets->emeraldVersion, 56, 92);
    if (showPrompt || inputConfirmed)
        DrawImage(renderer, &assets->pressStart, 40, 132);

    SDL_SetRenderDrawColor(renderer, inputConfirmed ? 0x70 : 0x18, inputConfirmed ? 0xff : 0x70, 0x90, 0xff);
    SDL_Rect status = {2, 156, inputConfirmed ? 36 : 12, 2};
    SDL_RenderFillRect(renderer, &status);
    SDL_RenderPresent(renderer);
}

static void ConfirmInput(SDL_Window *window, bool *inputConfirmed)
{
    *inputConfirmed = true;
    SDL_SetWindowTitle(window, "pokeemerald-expansion native title probe - INPUT OK");
}

int main(int argc, char **argv)
{
    SDL_Window *window = NULL;
    SDL_Renderer *renderer = NULL;
    struct TitleAssets assets = {0};
    char assetDirectory[PATH_CAPACITY];
    int rayquazaX = 56;
    int rayquazaY = 28;
    bool running = true;
    bool inputConfirmed = false;
    int exitCode = EXIT_FAILURE;

    if (SDL_Init(SDL_INIT_VIDEO | SDL_INIT_GAMECONTROLLER) != 0)
    {
        fprintf(stderr, "SDL initialization failed: %s\n", SDL_GetError());
        return EXIT_FAILURE;
    }

    if (!ResolveAssetDirectory(assetDirectory, sizeof(assetDirectory), argc > 1 ? argv[1] : NULL))
    {
        fprintf(stderr, "Could not find Expansion title assets. Pass graphics/title_screen as the first argument.\n");
        goto cleanup;
    }

    SDL_SetHint(SDL_HINT_RENDER_SCALE_QUALITY, "nearest");
    window = SDL_CreateWindow("pokeemerald-expansion native title probe",
                              SDL_WINDOWPOS_CENTERED,
                              SDL_WINDOWPOS_CENTERED,
                              LOGICAL_WIDTH * 3,
                              LOGICAL_HEIGHT * 3,
                              SDL_WINDOW_RESIZABLE | SDL_WINDOW_ALLOW_HIGHDPI);
    if (window == NULL)
        goto cleanup;

    renderer = SDL_CreateRenderer(window, -1, SDL_RENDERER_ACCELERATED | SDL_RENDERER_PRESENTVSYNC);
    if (renderer == NULL)
        renderer = SDL_CreateRenderer(window, -1, SDL_RENDERER_SOFTWARE);
    if (renderer == NULL)
        goto cleanup;
    SDL_RenderSetLogicalSize(renderer, LOGICAL_WIDTH, LOGICAL_HEIGHT);

    if (!LoadTitleAssets(renderer, assetDirectory, &assets))
        goto cleanup;

    while (running)
    {
        SDL_Event event;
        while (SDL_PollEvent(&event))
        {
            if (event.type == SDL_QUIT)
                running = false;
            else if (event.type == SDL_KEYDOWN)
            {
                switch (event.key.keysym.sym)
                {
                case SDLK_ESCAPE:
                    running = false;
                    break;
                case SDLK_LEFT:
                    rayquazaX -= 2;
                    ConfirmInput(window, &inputConfirmed);
                    break;
                case SDLK_RIGHT:
                    rayquazaX += 2;
                    ConfirmInput(window, &inputConfirmed);
                    break;
                case SDLK_UP:
                    rayquazaY -= 2;
                    ConfirmInput(window, &inputConfirmed);
                    break;
                case SDLK_DOWN:
                    rayquazaY += 2;
                    ConfirmInput(window, &inputConfirmed);
                    break;
                case SDLK_RETURN:
                case SDLK_SPACE:
                case SDLK_z:
                    ConfirmInput(window, &inputConfirmed);
                    break;
                default:
                    break;
                }
            }
            else if (event.type == SDL_CONTROLLERBUTTONDOWN)
            {
                ConfirmInput(window, &inputConfirmed);
            }
        }

        bool showPrompt = (SDL_GetTicks64() / 500U) % 2U == 0;
        RenderTitle(renderer, &assets, rayquazaX, rayquazaY, inputConfirmed, showPrompt);
    }

    exitCode = EXIT_SUCCESS;

cleanup:
    if (exitCode != EXIT_SUCCESS && SDL_GetError()[0] != '\0')
        fprintf(stderr, "SDL error: %s\n", SDL_GetError());
    DestroyTitleAssets(&assets);
    SDL_DestroyRenderer(renderer);
    SDL_DestroyWindow(window);
    SDL_Quit();
    return exitCode;
}
