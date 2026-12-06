# Route 104 and Petalburg Woods

This editable Emerald Forge project preserves the recovered historical layouts for Route 104, Petalburg Woods, Mr. Briney's House, and Pretty Petal Flower Shop. Route 104 remains one native 40x80 map; South and North are campaign segments, not separate map identities.

The project contains the exact imported geometry, visual layers, terrain, collision, elevation, and internal warps. The two-tile doors in each interior share one exterior destination; the second interior warp is explicitly one-way to represent that source relationship.

It now also includes ordinary native NPC and item-pickup content for Route 104, Petalburg Woods, Mr. Briney's House, and the flower shop. These actors use campaign graphics and native dialogue/give-item actions. Unsupported historical rewards are left as explicit pending limitations rather than simulated successes.

External campaign links and the full Team Aqua scene remain incomplete. The Team Aqua encounter still requires a native trainer-battle action, scripted actor movement, persistent visibility, and save-backed post-battle state. Wild encounter tables, trainer teams, and several historical item IDs are represented in the integration handoff and source inspection, but are not invented into the native schema.

## Local artwork

The atlas PNGs are generated local development copies and are intentionally excluded from Git. Do not redistribute them without checking the applicable asset permissions. To regenerate them, provide a local historical source checkout containing the required map, layout, tileset, and palette resources:

```powershell
.\content\authored\maps\Route104Campaign\materialize.ps1 `
  -SourceBundle 'C:\path\to\phase2-native-runtime' `
  -ForgeCliProject 'C:\path\to\Emerald.Forge.Cli.csproj'
```

After the Forge import change is integrated, `-ForgeCliProject` can be omitted. The script reimports all four maps with timed source animations, verifies the authored map identities, dimensions, and geometry against the recovered source, then materializes only the local atlas PNGs. Open this folder's `project.json` in Forge Studio after materialization.

The imported layouts were recovered from `phase2/native-runtime` at `e3ecd96adac04644015918cc891cd3261617b74e`. The native project can be rebuilt with `content build`; its external campaign connections must be coordinated with the existing Estuary Trail and Rustboro topology before integration.
