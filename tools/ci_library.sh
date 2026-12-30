#!/usr/bin/env bash
# Unity's Library folder, made small enough to keep between runs. GitHub keeps 10 GB for the whole repo and drops the
# oldest past that. On Dec 30 the Android Library alone packed to 11 GB, so nothing was ever kept and every run
# imported the whole game again. What is thrown away here is made again by any build; what is kept is the imported
# assets, the compiled shaders and the packages.
#   ci_library.sh sizes   what is in it
#   ci_library.sh trim    throw away what a build makes again anyway
#   ci_library.sh packed  how big it is once packed the way actions/cache packs it
set -u
cd "$(dirname "$0")/.." || exit 1
case "${1:-sizes}" in
  sizes) sudo du -sm Library 2>/dev/null; sudo du -m --max-depth=1 Library | sort -rn | head -20 ;;
  trim)
    for d in Bee PlayerDataCache BuildPlayerData TempArtifacts ScriptAssemblies SplashScreenCache il2cpp_android_arm64-v8a Il2cppBuildCache PramData; do
      [ -e "Library/$d" ] && echo "dropped $(sudo du -sm "Library/$d" | cut -f1) MB of $d" && sudo rm -rf "Library/$d"
    done; true ;;
  packed) echo "packed: $(( $(sudo tar -cf - Library | zstd -T0 -q -3 | wc -c) / 1048576 )) MB" ;;
esac
