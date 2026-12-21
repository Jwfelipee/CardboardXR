#!/bin/zsh
# Builds the iPhone app for TestFlight from a fresh clone of the public repository, checks it, and
# archives it signed by your Apple team. The archive then opens in Xcode's Organizer: select it and
# click Distribute App, then TestFlight & App Store, to upload it. This script uploads nothing.
#   CARDBOARDXR_TEAM_ID=ABCDE12345 zsh Tools/release_ios.sh 1.0.0
#   CARDBOARDXR_TEAM_ID=ABCDE12345 CARDBOARDXR_BUILD=2 zsh Tools/release_ios.sh 1.0.0   # a 2nd build of 1.0.0
# Built from the clone, not this folder, so the app holds what anyone can build from the repository:
# only the placeholder videos, never local ones. The app icon, which isn't in the repository, is
# copied in from this folder's Assets/_Project/Branding (see AppIcon.cs). The team id is on
# developer.apple.com under Membership details. Needs Xcode signed into an Apple ID on that team
# (Xcode > Settings > Accounts), an app record in App Store Connect with the app's bundle id, and the
# Unity version in the README.
# The first build in a fresh clone imports every asset, so it takes a while. Close the project in
# the Editor first. CARDBOARDXR_SOURCE builds from another repository instead, a git URL or a local
# path (its committed changes only), and CARDBOARDXR_BUNDLE_ID under another app id.
set -euo pipefail
VERSION=${1:?usage: CARDBOARDXR_TEAM_ID=ABCDE12345 zsh Tools/release_ios.sh 1.2.3}
TEAM=${CARDBOARDXR_TEAM_ID:?set CARDBOARDXR_TEAM_ID to your Apple team id (developer.apple.com, Membership details)}
P=${0:A:h:h}
BRANDING=Assets/_Project/Branding
REPO=${CARDBOARDXR_REPO:-brenpoly/CardboardXR}
SOURCE=${CARDBOARDXR_SOURCE:-https://github.com/$REPO.git}
[ -d $SOURCE ] && SOURCE=file://${SOURCE:A}
U=${UNITY:-/Applications/Unity/Hub/Editor/6000.6.8f1/Unity.app/Contents/MacOS/Unity}
WORK=${TMPDIR:-/tmp}/cardboardxr-release-ios
ARCHIVE=$WORK/CardboardXR-$VERSION.xcarchive

if pgrep -f "Unity.app/Contents/MacOS/Unity" >/dev/null; then echo "Unity is running; close it first"; exit 1; fi

echo "== cloning $SOURCE"
rm -rf $WORK
mkdir -p $WORK
git clone --quiet --depth 1 $SOURCE $WORK/src
COMMIT=$(git -C $WORK/src rev-parse HEAD)
# The icons aren't in the repository (.gitignore), so they come from this folder.
mkdir -p $WORK/src/$BRANDING
for icon in $P/$BRANDING/AppIcon*.png(N); do
    cp $icon $WORK/src/$BRANDING/
    echo "   icon ${icon:t}"
done

echo "== Unity export of $VERSION from ${COMMIT:0:7}"
# A folder that doesn't exist, so make_videos.sh copies nothing in.
CARDBOARDXR_VIDEOS=$WORK/none zsh $WORK/src/Tools/make_videos.sh
CARDBOARDXR_VERSION=$VERSION CARDBOARDXR_TEAM_ID=$TEAM \
    $U -batchmode -quit -projectPath $WORK/src -buildTarget iOS \
    -executeMethod ProjectBootstrap.StereoBuilder.BuildIos -logFile $WORK/unity.log || true
grep -E "\[Build\]|error CS" $WORK/unity.log | head -20
grep -q "Build Succeeded" $WORK/unity.log || { echo "Unity export failed; see $WORK/unity.log"; exit 1; }

echo "== checking the Xcode project"
X=$WORK/src/Builds/iOS
# A build without ARKit's native plugin still runs, just with no AR at all.
grep -q libUnityARKit $X/Unity-iPhone.xcodeproj/project.pbxproj || { echo "ARKit isn't in the Xcode project"; exit 1; }
# App Store Connect refuses a build without an opaque 1024 px icon: the store icon in Unity's own set,
# or the light (no appearance) one in the single-size set that AppIcon.cs writes.
ICONS=$X/Unity-iPhone/Images.xcassets/AppIcon.appiconset
MARKETING=$(plutil -convert json -o - $ICONS/Contents.json | python3 -c '
import json, sys
for i in json.load(sys.stdin)["images"]:
    if "filename" in i and (i.get("idiom") == "ios-marketing" or
                            (i.get("size") == "1024x1024" and "appearances" not in i)):
        print(i["filename"]); break')
[ -n "$MARKETING" ] || { echo "No 1024 px icon; save one as Assets/_Project/Branding/AppIcon.png"; exit 1; }
sips -g hasAlpha $ICONS/$MARKETING | grep -q "hasAlpha: no" || { echo "The 1024 px icon has transparency"; exit 1; }
# StreamingAssets end up in Data/Raw: only the placeholder videos may be there.
VIDEOS=$(find $X/Data/Raw -type f \( -iname "*.mp4" -o -iname "*.mov" -o -iname "*.m4v" \) ! -name "Sample_*" || true)
[ -z "$VIDEOS" ] || { echo "Holds videos besides the placeholders:"; echo $VIDEOS; exit 1; }
[ "$(plutil -extract ITSAppUsesNonExemptEncryption raw $X/Info.plist)" = false ] ||
    { echo "Info.plist doesn't declare ITSAppUsesNonExemptEncryption"; exit 1; }

echo "== archiving, signed by team $TEAM"
xcodebuild -project $X/Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release \
    -destination "generic/platform=iOS" -archivePath $ARCHIVE \
    -allowProvisioningUpdates DEVELOPMENT_TEAM=$TEAM CODE_SIGN_STYLE=Automatic \
    archive > $WORK/xcode.log 2>&1 || {
    grep -m 8 -E "error|No space left" $WORK/xcode.log
    echo "Xcode archive failed; the full output is in $WORK/xcode.log"
    exit 1
}
INFO=$ARCHIVE/Info.plist
echo "$(plutil -extract ApplicationProperties.CFBundleIdentifier raw $INFO)" \
    "$(plutil -extract ApplicationProperties.CFBundleShortVersionString raw $INFO)" \
    "build $(plutil -extract ApplicationProperties.CFBundleVersion raw $INFO), from ${COMMIT:0:7}"

echo "== opening in Xcode's Organizer"
open $ARCHIVE
echo "Select the archive, click Distribute App, then TestFlight & App Store."
