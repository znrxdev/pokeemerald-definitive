using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal sealed record SavedTelevision002(string Contract,TvShow002?[] Shows);
internal sealed record GameSaveStateV14Tv(JsonElement BaseSave,SavedTelevision002 Television);
internal sealed record GameSaveV14Tv(string Format,int SchemaVersion,string Compatibility,
    GameSaveStateV14Tv State,string IntegritySha256);

internal static class CampaignTelevisionCodec002
{
    internal const string Compatibility="canonical-domain-v14-opening-tv-records-v1";
    internal static byte[] Encode(byte[] baseSave,TelevisionState002 owner)
    {
        using var document=JsonDocument.Parse(baseSave);
        if(document.RootElement.GetProperty("schemaVersion").GetInt32()!=13)
            throw new InvalidDataException("Opening TV records require the explicit V13 daily owner.");
        var state=new GameSaveStateV14Tv(document.RootElement,new(TelevisionState002.Contract,owner.Shows.ToArray()));
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV14Tv(GameSaveJson.Format,14,Compatibility,state,Digest(state)),GameSaveJson.Options);
    }
    internal static DecodedGameSave001 Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");GameSaveJson.Shape(state,"baseSave television");
        var baseSave=state.GetProperty("baseSave");
        GameSaveJson.Shape(baseSave,"format schemaVersion compatibility state integritySha256");
        if(baseSave.GetProperty("schemaVersion").GetInt32()!=13)
            throw new InvalidDataException("V14 has one V13 base; recursive TV envelopes are invalid.");
        var television=state.GetProperty("television");GameSaveJson.Shape(television,"contract shows");
        foreach(var show in television.GetProperty("shows").EnumerateArray())
        {
            if(show.ValueKind==JsonValueKind.Null)continue;
            GameSaveJson.Shape(show,"kind trainerId playerName language masters numberOne caught failed shopping");
            foreach(var pair in new[]{("masters","caught caughtSpecies steps playerSpecies location"),
                ("numberOne","action count"),("caught","species nickname ball ballsUsed nicknameLanguage"),
                ("failed","playerSpecies opponentSpecies ballsUsed outcome location"),("shopping","location priceReduced purchases")})
                if(show.GetProperty(pair.Item1).ValueKind!=JsonValueKind.Null)GameSaveJson.Shape(show.GetProperty(pair.Item1),pair.Item2);
            if(show.GetProperty("shopping").ValueKind!=JsonValueKind.Null)
                foreach(var purchase in show.GetProperty("shopping").GetProperty("purchases").EnumerateArray())
                    GameSaveJson.Shape(purchase,"item quantity");
        }
        var envelope=JsonSerializer.Deserialize<GameSaveV14Tv>(bytes,GameSaveJson.Options);
        if(envelope?.State is not{Television:not null} payload||payload.Television.Contract!=TelevisionState002.Contract||
            envelope.IntegritySha256!=Digest(payload))throw new InvalidDataException("Missing or invalid V14 TV payload.");
        var owner=TelevisionState002.Restore(payload.Television.Shows);
        var decoded=GameSaveIdentityCodec001.Decode(JsonSerializer.SerializeToUtf8Bytes(payload.BaseSave,GameSaveJson.Options));
        if(decoded.DailyState002 is null||decoded.Domain.World.Flags.Contains("FLAG_SYS_GAME_CLEAR")||
            !decoded.Domain.World.Variables.TryGetValue(TraversalSession.TelevisionSteps002,out int steps)||steps is <0 or >0xFFFFFF)
            throw new InvalidDataException("TV records require their explicit opening campaign context and steps.");
        if(owner.Shows.Take(24).OfType<TvShow002>().Any(show=>
            show.TrainerId!=unchecked((ushort)decoded.PlayerIdentity!.OriginalTrainerId)||
            show.PlayerName!=decoded.Domain.World.PlayerName))
            throw new InvalidDataException("An unmixed opening TV record must retain the actual player's name and two ID bytes.");
        return decoded with{SchemaVersion=14,Television002=owner};
    }
    private static string Digest(GameSaveStateV14Tv state)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
}
