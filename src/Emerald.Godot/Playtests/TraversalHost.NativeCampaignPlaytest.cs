using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async void RunNativeCampaignProof(string phase)
    {
        try
        {
            var labStart = new MapPosition("MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB", 6, 5);
            var labPortal = new MapPosition(labStart.Map, 6, 6);
            var creek = new MapPosition("MAP_FORGE_CREEK", 2, 4);
            string flag = NativeWorldAdapter.FlagKey("forge-creekside-composition:met-guide");
            if (!_normalCampaign || !_session.IsCampaign || _requestedLoad != "gamesave-v1.json" ||
                _overworldOwner?.DeveloperAccessEnabled != false || _developerScenario is not null || _forgeLaunch is not null)
                throw new InvalidOperationException("The package did not load through the locked normal Continue path.");

            if (phase is "rustboro-services" or "rustboro-services-reload")
            {
                await ProveRustboro(phase);
                return;
            }
            if (phase.StartsWith("oldale-", StringComparison.Ordinal))
            {
                await ProveOldale(phase);
                return;
            }
            if (phase is "granite-rock-locked" or "granite-rock-authorized")
            {
                await ProveGraniteRocks(authorized: phase == "granite-rock-authorized");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "granite-bike" or "granite-bike-reload")
            {
                await ProveGraniteBicycle(reload: phase == "granite-bike-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dynamo-gym" or "dynamo-gym-reload")
            {
                await ProveDynamoGymCampaign(reload: phase == "dynamo-gym-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dynamo-rival" or "dynamo-rival-reload")
            {
                await ProveDynamoRival(reload: phase == "dynamo-rival-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dynamo-field" or "dynamo-field-reload")
            {
                await ProveDynamoField(reload: phase == "dynamo-field-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dynamo-secondary" or "dynamo-secondary-reload")
            {
                await ProveDynamoSecondary(reload: phase == "dynamo-secondary-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase == "dynamo-itemfinder")
            {
                await ProveDynamoItemfinder();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase == "dynamo-day-care-compatibility")
            {
                await ProveDayCareCompatibility();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase == "dynamo-acro-tricks")
            {
                await ProveAcroTricks();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "slateport-museum" or "slateport-museum-reload")
            {
                await ProveSlateportMuseum(reload: phase == "slateport-museum-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase == "slateport-shipyard")
            {
                await ProveSlateportShipyard();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "granite-floor" or "granite-floor-reload")
            {
                await ProveGraniteFloor(reload: phase == "granite-floor-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase == "devon-letter-reward")
            {
                await ProveDevonLetterReward();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dewford-music" or "aqua-music" or "slateport-voyage" or "slateport-potion")
            {
                if (phase == "dewford-music") await ProveCoastalMusic();
                else if (phase == "aqua-music") await ProveAquaMusic();
                else if (phase == "slateport-voyage") await ProveSlateportVoyage();
                else await ProveSlateportPotion();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase.StartsWith("roxanne-", StringComparison.Ordinal))
            {
                await ProveRoxanneCall(phase);
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }

            if (phase.StartsWith("pokenav-trainer-", StringComparison.Ordinal))
            {
                await ProveTrainerContact(phase);
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }

            if (phase is "pokenav" or "pokenav-reload" or "pokenav-contacts")
            {
                if (phase == "pokenav-contacts") await ProveAdditionalContacts();
                else await ProvePokenav(reload: phase == "pokenav-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }

            if (phase is "dewford-trend" or "dewford-trend-reload")
            {
                await ProveDewfordTrend(phase == "dewford-trend-reload");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dewford-hall" or "dewford-house" or "dewford-offline-interiors" or "rustboro-original-interiors")
            {
                if (phase == "dewford-hall") await ProveDewfordHall();
                else if (phase == "dewford-house") await ProveDewfordHouse();
                else if (phase == "dewford-offline-interiors") await ProveDewfordOfflineInteriors();
                else await ProveRustboroSecondaryInteriors();
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dewford-clinic" or "mauville-clinic")
            {
                await ProveCampaignClinic(mauville: phase == "mauville-clinic");
                GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "fishing-local" or "dynamo-route-fishing" or "dynamo-port-fishing")
            {
                MapPosition? shore = phase switch
                {
                    "dynamo-route-fishing" => new("MAP_ROUTE110", 11, 73),
                    "dynamo-port-fishing" => new("MAP_SLATEPORT_CITY", 38, 55),
                    _ => null
                };
                await ProveFishingLocal(shore);
                if (shore is { } water) await ProveDynamoWater(water);
                GD.Print($"FISHING_PASS {phase}");
                _sourceSounds?.PrepareProcessShutdown();
                GetTree().Quit();
                return;
            }
            if (phase is "dewford-dock" or "dewford-badge")
            {
                var dock = new MapPosition("MAP_DEWFORD_TOWN", 11, 9);
                RequirePosition(dock);
                if (_session.Catalogue.Find(dock.Map)?.OldRodEncounters is null ||
                    _session.Catalogue.Find("MAP_GRANITE_CAVE_STEVENS_ROOM") is null ||
                    _session.Catalogue.Find("MAP_DEWFORD_TOWN_GYM")?.Lighting?.ClearOnBadge != 2)
                    throw new InvalidOperationException("Missing coastal campaign data.");
                if (phase == "dewford-badge")
                {
                    var bag = _session.GameState.Inventory;
                    if (!_session.WorldSnapshot.Flags.Contains("FLAG_BADGE02_GET") ||
                        bag.Count(Emerald.Core.ItemId.Letter) != 0 ||
                        bag.Count(Emerald.Core.ItemId.SteelWingTm) != 1 ||
                        bag.Count(Emerald.Core.MachineCatalog.BulkUpTm) != 1 ||
                        bag.Count(Emerald.Core.MachineCatalog.FlashHm) != 1)
                        throw new InvalidOperationException("Lost campaign rewards on Continue.");
                }
                await CaptureForgeViewport(phase);
                await ForgeStep(Facing.Left);
                await ForgeStep(Facing.Right);
                RequirePosition(dock);
            }
            else if (phase == "write")
            {
                RequirePosition(labStart);
                await ForgeStep(Facing.Down);
                RequirePosition(creek);
                Inject(nameof(Facing.Up));
                await WaitForge(() => _session.Snapshot.Facing == Facing.Up, "face the Creekside guide");
                Inject(null);
                await WaitForge(() => _session.SaveBlockedReason is null, "settle the turn in front of the Creekside guide");
                await ForgeDialogue("The footpath is open.", "native-campaign-guide");
                if (!_session.WorldSnapshot.Flags.Contains(flag))
                    throw new InvalidOperationException("The installed event did not commit its package-scoped progress.");
                await SaveForgeCampaignProof(overwrite: true);
            }
            else
            {
                RequirePosition(creek);
                if (!_session.WorldSnapshot.Flags.Contains(flag))
                    throw new InvalidOperationException("Continue omitted native progress from the normal save.");
                await CaptureForgeViewport("native-campaign-reloaded");
                await ForgeStep(Facing.Left);
                await ForgeStep(Facing.Right);
                RequirePosition(labPortal);
                await ForgeStep(Facing.Up);
                RequirePosition(labStart);
                await CaptureForgeViewport("native-campaign-return");
            }
            GD.Print($"NATIVE_CAMPAIGN_PASS {phase}");
            _sourceSounds?.PrepareProcessShutdown();
            GetTree().Quit();
        }
        catch (Exception error) { Fail(error); }

        void RequirePosition(MapPosition expected)
        {
            if (_session.WorldSnapshot.Position != expected || !_nodes.TryGetValue(expected.Map, out var node) || !node.Visible)
                throw new InvalidOperationException($"Expected the visible map and position {expected}, found {_session.WorldSnapshot.Position}.");
        }
    }
}
