# Superchain production replay checks

This harness loads the actual plugin DLL. It requires the local Dalamud assemblies and a licensed FFXIV installation's `game/sqpack` directory; CI does not have the game data.

Build the plugin, then run:

```powershell
dotnet run --project Tests/SuperchainReplay -c Release -- --checks "<game/sqpack>"
dotnet run --project Tests/SuperchainReplay -c Release -- "<combat.log>" "<observations.json>" "<game/sqpack>"
python Tests/SuperchainReplay/verify-recordings.py "<observations.json>"
```

`PluginAssembly` can point to a downloaded release DLL. The synthetic checks exercise every party role, both mirrored layouts and shape pairs, both initial mutation assignments, both final near/far casts, duplicate packets, repeated contact, missed pops, missing contact evidence, moving targets, late third-wave attacks and opt-out/reset behavior.

The replay pass exercises the complete M12S phase-two state machine, emits pre-resolution predictions and personal instructions, and checks green markers throughout the mechanic. The Python verifier independently checks the recorded impact geometry, timing and pre-wave personal markers. It groups simultaneous packets to avoid treating temporary packet order as a visible dodge window.

## Recorded regression evidence

Data snapshot: `1705e9173bca9268686a5392685238817c576675`.

| Recording SHA-256 | Coverage |
| --- | --- |
| `c836724d4234316656ed948842ef58a20c160c4c587efad2c94f4bc78f48a824` | Five newer Wakening sequences, including the incorrectly delayed west donut |
| `e9f7eaa9a128d3182d420318b0509f2199ea2961812d7dd61982cc4880635728` | A second player's view of those same five sequences |
| `d111ad5f80e97027afacb9c16648ec97a3bbd4aa45cdb7f6c6a830ba97111b8a` | Three older sequences, including the delayed third-wave west cones |

These are eight distinct sequences, not thirteen independent pulls. Some end in wipes; unavailable/dead-player markers are not counted as validated guidance. Raw recordings stay outside the source repository.

The two independent observed failures in 1.31.0.0 were:

- A Bloody Burst contact had a blue orb about 2.15y away and a green donut 4.835y away. The old five-yalm proximity rule delayed both, although the donut actually fired in the first wave.
- A naturally second-wave orb was contacted and fired one wave later. The old two-wave model predicted it early and removed the warning before impact.

Selected strategy: [WTFDIG modified / clone relative / Banana Codex / DN uptime](https://wtfdig.info/74/m12s#modified::clonerel:bc:dnuptime), Superchain section. Source snapshot `aa793755343179259e211eb60def2d85d59c33ac`; cactbot comparison `33896d3e20a0e0e69d5ab3d5b8bc0129a13615bd`. Pop assignment is tank north, other initial-beta players south, on the all-far side. Initial alpha waits clear. The final near/far action uses the current, swapped mutation. Contact attribution remains an inference from recorded positions; ambiguous evidence suppresses personal green markers.

## Additional December 2 session (local edits, not released)

Snapshot `8af7ea0a1fb92999e552ac97d7f588fc29e13f3e` adds recordings `0852b2fa6e10676f39dccf1c7391d4128be5fefacc81696fa27fe6ee41a192ea` and `593a26cb9aace53094b0dffb1b807443bc2a1b63cb856354921d7e18f28a34da`: two views of thirteen full phase-two pulls, nine Superchains and eight Idyllic openers. Six reach the first stored-AOE/platform sequence. None reaches actual elemental tower resolution or Temporal Curtain in this session.

Server event 33708 identifies the same contacted orange orb at 2.999y in one view and 3.317y in the other, with the next orb more than 7y away. The contact tolerance now accepts that uniquely nearest orb without marking neighboring objects as delayed.

The synthetic checks also cover Idyllic's first stored AOE wave: the five-second preview cast must finish before the 29.3-second delay, and resolving the circle must not erase the four cones that follow. The stored layout is retained for later replays. Late portal/reenactment timing is outside these new recordings' coverage.
