#ifndef TECHGUY_NOIR_CONTOUR
#define TECHGUY_NOIR_CONTOUR
// Distance to the wall of a room with a drawn contour, written by NoirRoomArt: .5 on the wall line, more on the floor.
TEXTURE2D(_NoirContour);
SAMPLER(sampler_NoirContour);

// area: xy = corner in the world, zw = 1 / size in metres. Zero cuts nothing. 10 cm to spare, so a mark that touches the wall stays whole.
void NoirCutAtContour(float2 positionWS, float4 area)
{
    if (area.z <= 0) return;
    float distance = (SAMPLE_TEXTURE2D_LOD(_NoirContour, sampler_NoirContour, (positionWS - area.xy) * area.zw, 0).r - .5) * 2.4;
    clip(distance + .1);
}
#endif
