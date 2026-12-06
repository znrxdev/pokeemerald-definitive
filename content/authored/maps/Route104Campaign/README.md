# Route 104 and Petalburg Woods

This editable Emerald Forge project preserves the recovered geometry, map identities, coordinates, layers, elevations, and internal warps for Route 104, Petalburg Woods, Mr. Briney's House, and Pretty Petal Flower Shop. The Route 104 map remains a single 40x80 map; its north and south portions are campaign segments, not separate identities.

## Native campaign content

`project.json` now contains the complete 12-slot terrestrial encounter definitions for Route 104 and Petalburg Woods, including the original order, levels, rate, and slot weights. It also declares the supported one-on-one trainer parties and payouts, and adds Lyle and James to the forest. The source parties use level-derived moves, so native party members omit `moves` and the runtime resolves the species' level-up set. Interacting with a trainer starts the battle; automatic trainer sight detection is not implemented. Rematches are not represented.

The original Gina and Mia encounter is a double battle and is deliberately not converted into two single battles. Their source party is Seedot level 6 and Lotad level 6; native double-battle support is pending. The project retains Ivan's Magikarp levels 5, 6, and 7; Darian's Magikarp level 9; and James's two Nincada at level 6, but the runtime has no executable data for these species. Winston and Cindy each have a Zigzagoon holding a Nugget. Although the trainer schema has a `heldItem` field, the current item catalog/validator does not expose Nugget as a supported holdable item, so this source detail is documented rather than omitted silently. Their Full Restore battle-use items cannot be represented by the native trainer contract and have not been simulated.

Petalburg Woods includes both original Team Aqua coordinate triggers at `(26,23)` and `(27,23)`, the Devon employee and Aqua Grunt at their recovered starting positions, both approach paths, actor entrances/exits, and the Poochyena level 9 battle. The event uses save-backed story and reward flags, hides the actors after the scene, and attempts the Great Ball only once. If the Bag is full, the scene still completes without silently retrying the reward.

## Runtime limitations

The complete source project intentionally retains all 12 ordered Petalburg Woods land slots. Slot 10 is Slakoth level 5 with weight 1; slot 12 is Slakoth level 6 with weight 1. `world validate` currently rejects these two slots because Slakoth is unavailable in the gameplay catalog. It also reports missing executable data for the retained Magikarp and Nincada trainer parties. Do not remove or substitute these source definitions to make validation pass; those are explicit runtime dependencies.

Other unsupported source behavior is not faked with progression flags or substitute rewards: water and fishing encounters, trainer sight detection, double battles, and rematches; the Chesto Berry, Miracle Seed, PP Up, X Accuracy, and Bullet Seed TM rewards; Winston and Cindy's held Nugget, trainer-use items; and the progression gate for the Route 104 White Herb florist. The map keeps ordinary contextual dialogue where it does not claim an unsupported reward. Cuttable trees remain visual obstacles without a working Cut service.

Because of the catalog dependencies above, the full authored project does not yet validate or build as a playable package. The local test package at `.artifacts/route104-petalburg-partial/forge-package.json` compiles all four maps, the six runtime-supported trainers, and Route 104's 12 land slots. Its temporary source projection excludes Ivan and Darian (Magikarp), James (Nincada), and the Petalburg Woods land table with the two Slakoth slots. The authored encounter tables retain all original slots; unsupported trainer parties and inventory details are documented above rather than fabricated in the native contract.

`Route104NativeCampaignTests` drives each Aqua trigger through victory, loss, a full Bag, post-battle movement, save/reload, and re-entry. All six focused cases pass. The materializer also completed a source import from the local historical checkout with zero unresolved or extra cells. This checkout has no Godot executable or game/Studio distribution, so the four maps have not been opened interactively and the package has not had a graphical playtest.

## Local artwork

Atlas PNGs are local development copies and are intentionally excluded from Git. Check the applicable asset permissions before redistributing them. To regenerate them, provide a local historical source checkout containing the required map, layout, tileset, and palette resources:

```powershell
.\content\authored\maps\Route104Campaign\materialize.ps1 `
  -SourceBundle 'C:\path\to\phase2-native-runtime' `
  -ForgeCliProject 'C:\path\to\Emerald.Forge.Cli.csproj'
```

After the Forge import change is integrated, `-ForgeCliProject` can be omitted. The script reimports all four maps with timed source animations and checks exact per-cell terrain, elevation, and graphical-layer data, along with map navigation, connections, warps, and tileset resource references. Actor and event content is intentionally excluded because it is authored campaign content. It then materializes only local atlas PNGs. The imported layouts were recovered from `phase2/native-runtime` at `e3ecd96adac04644015918cc891cd3261617b74e`.

The native project can be rebuilt with `content build` after the runtime dependencies are available. Coordinate any external campaign links with the owners of the accepted Estuary Trail and Rustboro topology before integration.
