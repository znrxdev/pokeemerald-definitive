using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Emerald.MapImport;
using Godot;
using File = System.IO.File;

/// <summary>Selective original indexed Battle assets; no C execution, source
/// mutation, sprite redesign, resizing or new image parser. Every published
/// pixel comes from PngCodec plus the effective original BGR555 palette.</summary>
public static class BattleVisualAssets003
{
    private sealed record Asset(string Name,string Source,string? Palette,int FrameWidth,int FrameHeight,
        int FrameCount,int DefaultFrame,string Use,string SourceReference);

    private static readonly Asset[] Assets =
    [
        new("impact","graphics/battle_anims/sprites/impact.png",null,32,32,1,0,
            "Basic32px hit splat; affine animation owns scale, source duration8ticks",
            "src/battle_anim_normal.c:171-215; B_NEW_IMPACT_PALETTE FALSE"),
        new("scratch","graphics/battle_anims/sprites/scratch.png","graphics/battle_anims/sprites/impact.png",32,32,5,0,
            "Scratch native5frames; each frame4ticks",
            "src/battle_anim_effects_3.c:120-141; scratch shares Impact palette"),
        new("orb","graphics/battle_anims/sprites/orbs.png",null,16,16,3,2,
            "Absorption orb starts at tile8, i.e. third16x16 frame; target-to-user arc",
            "src/battle_anim_effects_1.c:483-508,575-583,3171-3189"),
        new("heal-star","graphics/battle_anims/sprites/blue_star.png",null,32,32,7,0,
            "Healing star source frame sequence0,1,2,3,4,5,6,0 durations2,2,2,3,5,3,2,2",
            "src/battle_anim_effects_1.c:1984-2012"),
        new("ring","graphics/battle_anims/sprites/gold_ring.png",null,16,32,1,0,
            "Supersonic growing ring; six emissions separated2ticks; travel30ticks",
            "src/battle_anim_effects_2.c:255-294; data/battle_anim_scripts.s:19276-19297"),
        new("confuse-ray","graphics/battle_anims/sprites/yellow_ball.png",null,16,16,1,0,
            "ConfuseRay bouncing projectile and61tick target spiral",
            "src/battle_anim_ghost.c:61-78,252-368"),
        new("focus-energy","graphics/battle_anims/sprites/focus_energy.png",null,16,32,4,0,
            "Endure particles at the user; source frame durations4,12,4,4",
            "src/battle_anim_effects_1.c:1780-1804,6126; data/battle_anim_scripts.s:25644"),
        new("water-bubble","graphics/battle_anims/sprites/small_bubbles.png",null,16,16,2,0,
            "WaterGun projectile uses frame0, droplets frame1; native sheet has extra8rows",
            "src/battle_anim_water.c:305-344; not the unrelated water_gun.png resource"),
        new("water-impact","graphics/battle_anims/sprites/water_impact.png",null,32,32,1,0,
            "Water hit splat; same source affine timing as ordinary hitsplat",
            "src/battle_anim_normal.c:224-233"),
        new("ember","graphics/battle_anims/sprites/small_ember.png",null,32,32,5,0,
            "Ember projectile/flare native5frames4ticks; effective B_NEW_EMBER_PARTICLES FALSE",
            "src/battle_anim_fire.c:205-238; include/config/battle.h:412"),
        new("noise-line","graphics/battle_anims/sprites/noise_line.png","graphics/battle_anims/sprites/hit_duplicate.png",32,32,4,0,
            "Growl/Roar noise lines; source anim pairs0/1 and2/3 at3ticks, lifetime14",
            "src/battle_anim_effects_3.c:854-885,4083-4126"),
        new("string-thread","graphics/battle_anims/sprites/web_thread.png","graphics/battle_anims/sprites/string.png",8,8,1,0,
            "StringShot travelling thread; source speed512, wave amplitude20",
            "src/battle_anim_bug.c:85-91,231-268; data/battle_anim_scripts.s:25733"),
        new("string-wrap","graphics/battle_anims/sprites/string.png",null,64,32,1,0,
            "StringShot target wraps, lifetime51ticks, blink every3ticks",
            "src/battle_anim_bug.c:93-100,270-301"),
        new("sand","graphics/battle_anims/sprites/mud_sand_0.png","graphics/battle_anims/sprites/mud_sand.pal",8,8,1,0,
            "SandAttack dirt first tile; source visual Random2 jitter must be a separate visual adaptation",
            "graphics_file_rules.mk:86-88; src/battle_anim_ground.c:65-72,197-220"),
        new("poke-ball","graphics/balls/poke.png",null,16,16,3,0,
            "Original Pokeball closed/rotation frames, never redesigned",
            "src/data/graphics/pokeballs.h:4-5; src/pokeball.c"),
        new("ball-open","graphics/balls/open.png","graphics/balls/poke.png",16,16,1,0,
            "Original open Pokeball graphics reuse the active Poke palette",
            "src/data/graphics/pokeballs.h:85; src/pokeball.c:1418"),
        new("trainer-rick","graphics/trainers/front_pics/bug_catcher.png",null,64,64,1,0,
            "Rick's original TRAINER_PIC_BUG_CATCHER",
            "src/data/trainers.h TRAINER_RICK; src/data/graphics/trainers.h:237-239"),
        new("trainer-allen","graphics/trainers/front_pics/youngster.png",null,64,64,1,0,
            "Allen's original TRAINER_PIC_YOUNGSTER",
            "src/data/trainers.h TRAINER_ALLEN; src/data/graphics/trainers.h:170-171"),
        new("trainer-tiana","graphics/trainers/front_pics/lass.png",null,64,64,1,0,
            "Tiana's original TRAINER_PIC_LASS",
            "src/data/trainers.h TRAINER_TIANA; src/data/graphics/trainers.h:250-251"),
        new("player-brendan-back","graphics/trainers/back_pics/brendan.png","graphics/trainers/palettes/brendan.pal",64,64,4,0,
            "Original four trainer back frames; no003 redesign or earlier clothing recolor",
            "src/data/graphics/trainers.h; existing original-hero restoration contract"),
        new("player-may-back","graphics/trainers/back_pics/may.png","graphics/trainers/palettes/may.pal",64,64,4,0,
            "Original four trainer back frames; no003 redesign or earlier clothing recolor",
            "src/data/graphics/trainers.h; existing original-hero restoration contract"),
        new("player-brendan-front","graphics/trainers/front_pics/brendan.png","graphics/trainers/palettes/brendan.pal",64,64,1,0,
            "Original Brendan front for authentic rival/intro contexts",
            "src/data/graphics/trainers.h; existing original-hero restoration contract"),
        new("player-may-front","graphics/trainers/front_pics/may.png","graphics/trainers/palettes/may.pal",64,64,1,0,
            "Original May front for authentic rival/intro contexts",
            "src/data/graphics/trainers.h; existing original-hero restoration contract")
    ];

    public static void Build(string root)
    {
        string sourceRoot=Path.GetFullPath(root);
        if(!Directory.Exists(sourceRoot))throw new DirectoryNotFoundException(sourceRoot);
        var source=new SourceBundle(sourceRoot);
        string output=ProjectSettings.GlobalizePath("res://BattleAnimations003");
        Directory.CreateDirectory(output);
        var receipts=new List<object>();

        byte[] Read(string relative)
        {
            // SourceBundle confines lexical paths. Also reject reparse points
            // along each requested source chain, rather than following a link.
            string full=Path.GetFullPath(Path.Combine(sourceRoot,relative));
            string prefix=sourceRoot.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if(!full.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Source asset escapes explicit root.");
            for(var path=new FileInfo(full) as FileSystemInfo;path is not null;path=path is FileInfo file?file.Directory:((DirectoryInfo)path).Parent)
            {
                if((path.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked source asset is not an authorized static input: "+path.FullName);
                if(string.Equals(path.FullName.TrimEnd(Path.DirectorySeparatorChar),sourceRoot.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))break;
            }
            return source.Bytes(relative);
        }

        ushort[] Palette(string relative)
        {
            byte[] bytes=Read(relative);
            if(relative.EndsWith(".pal",StringComparison.OrdinalIgnoreCase))return MapImporter.ReadPalette(Encoding.UTF8.GetString(bytes));
            // Validate structure and CRC with the existing indexed decoder.
            _=PngCodec.ReadIndexed(bytes);
            int offset=8;
            while(offset+12<=bytes.Length)
            {
                int length=checked((int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset,4)));
                if(Encoding.ASCII.GetString(bytes,offset+4,4)=="PLTE")
                {
                    if(length<48||length%3!=0)throw new InvalidDataException("Expected original16color PNG palette.");
                    return Enumerable.Range(0,16).Select(i=>(ushort)((bytes[offset+8+i*3]>>3)|((bytes[offset+9+i*3]>>3)<<5)|((bytes[offset+10+i*3]>>3)<<10))).ToArray();
                }
                offset=checked(offset+length+12);
            }
            throw new InvalidDataException("Original asset palette missing: "+relative);
        }

        void Publish(string path,byte[] bytes)
        {
            if(File.Exists(path))
            {
                if(!File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))throw new IOException("Preserve differing existing asset; select a new version: "+path);
                return;
            }
            using var stream=new FileStream(path,FileMode.CreateNew,System.IO.FileAccess.Write,FileShare.None);
            stream.Write(bytes);stream.Flush(true);
        }

        string configuration=Encoding.UTF8.GetString(Read("include/config/battle.h"));
        foreach(string option in new[]{"B_NEW_EMBER_PARTICLES","B_NEW_IMPACT_PALETTE"})
            if(!Regex.IsMatch(configuration,@"^#define\s+"+option+@"\s+FALSE\b",RegexOptions.Multiline))
                throw new NotSupportedException("Effective native asset configuration changed: "+option);
        // Record the static declarations that select the resources. They are
        // provenance inputs only, never compiled or run by this importer.
        foreach(string reference in new[]{"src/graphics.c","src/data/battle_anim.h","src/data/graphics/pokeballs.h","src/data/graphics/trainers.h"})_=Read(reference);

        foreach(var asset in Assets)
        {
            var indexed=PngCodec.ReadIndexed(Read(asset.Source));
            if(indexed.Width!=asset.FrameWidth||indexed.Height<asset.FrameHeight*asset.FrameCount
                ||asset.DefaultFrame<0||asset.DefaultFrame>=asset.FrameCount)
                throw new InvalidDataException("Unreviewed asset geometry: "+asset.Name);
            string paletteSource=asset.Palette??asset.Source;
            ushort[] palette=Palette(paletteSource);
            byte[] rgba=PngCodec.FrameRgba(indexed,palette,0,0,indexed.Width,indexed.Height);
            byte[] png=PngCodec.WriteRgba(indexed.Width,indexed.Height,rgba);
            string name=asset.Name+".png",path=Path.Combine(output,name);
            Publish(path,png);
            string import=$"[remap]\nimporter=\"texture\"\ntype=\"CompressedTexture2D\"\n[deps]\nsource_file=\"res://BattleAnimations003/{name}\"\n[params]\ncompress/mode=0\nmipmaps/generate=false\nprocess/fix_alpha_border=false\nprocess/premult_alpha=false\nprocess/size_limit=0\n";
            // Godot rewrites import metadata with cache identifiers. Preserve it
            // on repeat imports; source PNG bytes remain strictly verified.
            if(!File.Exists(path+".import"))Publish(path+".import",Encoding.UTF8.GetBytes(import));
            receipts.Add(new
            {
                name=asset.Name,texture="res://BattleAnimations003/"+name,
                width=indexed.Width,height=indexed.Height,frameWidth=asset.FrameWidth,frameHeight=asset.FrameHeight,
                frameCount=asset.FrameCount,defaultFrame=asset.DefaultFrame,extraSourceRows=indexed.Height-asset.FrameHeight*asset.FrameCount,
                source=asset.Source,paletteSource,paletteRule="Native RGB8 -> BGR555 -> replicated RGB5; original index0 transparent; no resize or color refinement",
                sha256=Convert.ToHexString(SHA256.HashData(png)),rgbaSha256=Convert.ToHexString(SHA256.HashData(rgba)),
                use=asset.Use,sourceReference=asset.SourceReference
            });
        }
        byte[] manifest=JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema=1,kind="ORIGINAL_STATIC_BATTLE_ASSETS_NOT_FULL_ANIMATION_PARITY",sourceRoot,
            sources=source.Sources,assets=receipts,
            effectiveConfiguration=new{newEmberParticles=false,newImpactPalette=false},
            runtimePolicy="nearest; original scale; separate deterministic visual time; no battle RNG",
            limits="Assets alone do not certify source choreography, GBA blend/scanline emulation, audio, all moves or gameplay"
        },new JsonSerializerOptions{WriteIndented=true});
        Publish(Path.Combine(output,"manifest.json"),manifest);
        GD.Print("BATTLE_VISUAL_ASSETS003 PASS "+receipts.Count+" original assets; static source reads only");
    }
}
