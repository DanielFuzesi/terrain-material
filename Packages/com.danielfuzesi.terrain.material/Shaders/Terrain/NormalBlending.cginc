#ifndef NORMAL_BLENDING_INCLUDED
#define NORMAL_BLENDING_INCLUDED

// RNM (Reoriented Normal Mapping) blending
float3 blend_rnm_normals(float3 base_normal, float3 tex_normal) {
    base_normal.y += 1.0f;
    tex_normal.xyz = tex_normal.xzy;
    tex_normal.xz *= -1.0f;
    
    float3 dot_normals = dot(base_normal, tex_normal);
    tex_normal *= base_normal.y;
    base_normal = base_normal * dot_normals;
    
    return base_normal - tex_normal;
}

#endif