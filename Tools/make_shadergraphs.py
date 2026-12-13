"""Generator 2 Shader Graph (URP Lit) untuk FP Bikini Bottom.
SG_EmissionPulse : emission berdenyut (Time -> Sine -> Remap) x _EmissionColor (HDR).
SG_SeaweedWave   : vertex displacement gelombang (Position(Object) + Sine(Time) x tinggi).
Pemakaian: python make_shadergraphs.py <folder output>"""
import json, sys, uuid, os

def nid(): return uuid.uuid4().hex

class Graph:
    def __init__(self):
        self.objs = []; self.nodes = []; self.edges = []; self.props = []
        self.vblocks = []; self.fblocks = []
    def add(self, o): self.objs.append(o); return o
    # ---------- slots ----------
    def slot(self, typ, sid, name, out, value=None, default=None, cap=3, extra=None, shader_name=None):
        s = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph." + typ, "m_ObjectId": nid(),
             "m_Id": sid, "m_DisplayName": name, "m_SlotType": 1 if out else 0, "m_Hidden": False,
             "m_ShaderOutputName": shader_name or name, "m_StageCapability": cap}
        if value is not None: s["m_Value"] = value
        if default is not None: s["m_DefaultValue"] = default
        if typ not in ("DynamicVectorMaterialSlot", "DynamicValueMaterialSlot"): s["m_Labels"] = []
        if extra: s.update(extra)
        return self.add(s)
    def v1(self, sid, name, out, val=0.0, cap=3, sn=None): return self.slot("Vector1MaterialSlot", sid, name, out, val, val, cap, shader_name=sn)
    def v2(self, sid, name, val, sn=None): return self.slot("Vector2MaterialSlot", sid, name, False, {"x": val[0], "y": val[1]}, {"x": 0.0, "y": 0.0}, shader_name=sn)
    def dyn(self, sid, name, out, val=0.0):
        v = {k: val for k in "xyzw"}
        return self.slot("DynamicVectorMaterialSlot", sid, name, out, v, {k: 0.0 for k in "xyzw"})
    def dmat(self, sid, name, out, val=0.0):
        m = {f"e{i}{j}": val for i in range(4) for j in range(4)}
        ident = {f"e{i}{j}": (1.0 if i == j else 0.0) for i in range(4) for j in range(4)}
        return self.slot("DynamicValueMaterialSlot", sid, name, out, m, ident)
    # ---------- nodes ----------
    def node(self, typ, name, x, y, slots, extra=None, version=0):
        n = {"m_SGVersion": version, "m_Type": "UnityEditor.ShaderGraph." + typ, "m_ObjectId": nid(),
             "m_Group": {"m_Id": ""}, "m_Name": name,
             "m_DrawState": {"m_Expanded": True, "m_Position": {"serializedVersion": "2", "x": float(x), "y": float(y), "width": 160.0, "height": 120.0}},
             "m_Slots": [{"m_Id": s["m_ObjectId"]} for s in slots], "synonyms": [], "m_Precision": 0,
             "m_PreviewExpanded": False, "m_DismissedVersion": 0, "m_PreviewMode": 0,
             "m_CustomColors": {"m_SerializableColors": []}}
        if extra: n.update(extra)
        self.add(n); self.nodes.append(n); return n
    def block(self, desc, slot, vertex):
        n = self.node("BlockNode", desc, 0, 0, [slot], {"m_SerializedDescriptor": desc, "m_PreviewExpanded": True})
        (self.vblocks if vertex else self.fblocks).append(n); return n
    def link(self, a, aslot, b, bslot):
        self.edges.append({"m_OutputSlot": {"m_Node": {"m_Id": a["m_ObjectId"]}, "m_SlotId": aslot},
                           "m_InputSlot": {"m_Node": {"m_Id": b["m_ObjectId"]}, "m_SlotId": bslot}})
    # ---------- properties ----------
    def prop_common(self, typ, name, version):
        p = {"m_SGVersion": version, "m_Type": "UnityEditor.ShaderGraph.Internal." + typ, "m_ObjectId": nid(),
             "m_Guid": {"m_GuidSerialized": str(uuid.uuid4())}, "m_Name": name, "m_DefaultRefNameVersion": 1,
             "m_RefNameGeneratedByDisplayName": name, "m_DefaultReferenceName": "_" + name,
             "m_OverrideReferenceName": "", "m_GeneratePropertyBlock": True, "m_UseCustomSlotLabel": False,
             "m_CustomSlotLabel": "", "m_DismissedVersion": 0, "m_Precision": 0, "overrideHLSLDeclaration": False,
             "hlslDeclarationOverride": 0, "m_Hidden": False}
        self.add(p); self.props.append(p); return p
    def color_prop(self, name, rgba, hdr=False, main=False):
        p = self.prop_common("ColorShaderProperty", name, 3)
        p.update({"m_PerRendererData": False, "m_customAttributes": [],
                  "m_Value": dict(zip("rgba", rgba)), "isMainColor": main, "m_ColorMode": 1 if hdr else 0})
        return p
    def float_prop(self, name, val, rng=None):
        p = self.prop_common("Vector1ShaderProperty", name, 1)
        p.update({"m_Value": val, "m_FloatType": 1 if rng else 0, "m_RangeValues": {"x": rng[0] if rng else 0.0, "y": rng[1] if rng else 1.0}})
        return p
    def prop_node(self, prop, x, y):
        if prop["m_Type"].endswith("ColorShaderProperty"):
            s = self.slot("Vector4MaterialSlot", 0, prop["m_Name"], True, {k: 0.0 for k in "xyzw"}, {k: 0.0 for k in "xyzw"}, shader_name="Out")
        else:
            s = self.v1(0, prop["m_Name"], True, sn="Out")
        return self.node("PropertyNode", "Property", x, y, [s], {"m_Property": {"m_Id": prop["m_ObjectId"]}})
    # common math nodes (slot ids: inputs 0,1 output 2)
    def multiply(self, x, y, b=None):
        return self.node("MultiplyNode", "Multiply", x, y, [self.dmat(0, "A", False), self.dmat(1, "B", False, 1.0 if b is None else b), self.dmat(2, "Out", True)])
    def addn(self, x, y):
        return self.node("AddNode", "Add", x, y, [self.dyn(0, "A", False), self.dyn(1, "B", False), self.dyn(2, "Out", True)])
    def sine(self, x, y):   # in 0, out 1
        return self.node("SineNode", "Sine", x, y, [self.dyn(0, "In", False), self.dyn(1, "Out", True)])
    def time(self, x, y):   # Time = slot 0
        names = ["Time", "Sine Time", "Cosine Time", "Delta Time", "Smooth Delta"]
        return self.node("TimeNode", "Time", x, y, [self.v1(i, n, True) for i, n in enumerate(names)])
    def remap(self, x, y, inmm, outmm):  # in 0, out 3
        return self.node("RemapNode", "Remap", x, y, [self.dyn(0, "In", False), self.v2(1, "In Min Max", inmm, "InMinMax"),
                                                      self.v2(2, "Out Min Max", outmm, "OutMinMax"), self.dyn(3, "Out", True)])
    # ---------- master stack ----------
    def master(self):
        z3 = {"x": 0.0, "y": 0.0, "z": 0.0}
        def vec3slot(typ, name, sn, cap, space=None, extra=None):
            e = {"m_Space": space} if space is not None else {}
            if extra: e.update(extra)
            return self.slot(typ, 0, name, False, dict(z3), dict(z3), cap, e, sn)
        self.vpos = self.block("VertexDescription.Position", vec3slot("PositionMaterialSlot", "Position", "Position", 1, 0), True)
        self.block("VertexDescription.Normal", vec3slot("NormalMaterialSlot", "Normal", "Normal", 1, 0), True)
        self.block("VertexDescription.Tangent", vec3slot("TangentMaterialSlot", "Tangent", "Tangent", 1, 0), True)
        self.fbase = self.block("SurfaceDescription.BaseColor", self.slot("ColorRGBMaterialSlot", 0, "Base Color", False, {"x": .5, "y": .5, "z": .5}, dict(z3), 2,
                                {"m_ColorMode": 0, "m_DefaultColor": {"r": .5, "g": .5, "b": .5, "a": 1.0}}, "BaseColor"), False)
        self.block("SurfaceDescription.NormalTS", vec3slot("NormalMaterialSlot", "Normal (Tangent Space)", "NormalTS", 2, 3), False)
        self.fmetal = self.block("SurfaceDescription.Metallic", self.v1(0, "Metallic", False, 0.0, 2), False)
        self.fsmooth = self.block("SurfaceDescription.Smoothness", self.v1(0, "Smoothness", False, 0.5, 2), False)
        self.femis = self.block("SurfaceDescription.Emission", self.slot("ColorRGBMaterialSlot", 0, "Emission", False, dict(z3), dict(z3), 2,
                                {"m_ColorMode": 1, "m_DefaultColor": {"r": 0.0, "g": 0.0, "b": 0.0, "a": 1.0}}), False)
        self.block("SurfaceDescription.Occlusion", self.v1(0, "Ambient Occlusion", False, 1.0, 2, "Occlusion"), False)
    def save(self, path, render_face=2):
        sub = self.add({"m_SGVersion": 2, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget",
                        "m_ObjectId": nid(), "m_WorkflowMode": 1, "m_NormalDropOffSpace": 0, "m_ClearCoat": False,
                        "m_BlendModePreserveSpecular": True})
        tgt = self.add({"m_SGVersion": 1, "m_Type": "UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget",
                        "m_ObjectId": nid(), "m_Datas": [], "m_ActiveSubTarget": {"m_Id": sub["m_ObjectId"]},
                        "m_AllowMaterialOverride": False, "m_SurfaceType": 0, "m_ZTestMode": 4, "m_ZWriteControl": 0,
                        "m_AlphaMode": 0, "m_RenderFace": render_face, "m_AlphaClip": False, "m_CastShadows": True,
                        "m_ReceiveShadows": True, "m_DisableTint": False, "m_AdditionalMotionVectorMode": 0,
                        "m_AlembicMotionVectors": False, "m_SupportsLODCrossFade": False, "m_CustomEditorGUI": "",
                        "m_SupportVFX": False})
        cat = self.add({"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph.CategoryData", "m_ObjectId": nid(),
                        "m_Name": "", "m_ChildObjectList": [{"m_Id": p["m_ObjectId"]} for p in self.props]})
        g = {"m_SGVersion": 3, "m_Type": "UnityEditor.ShaderGraph.GraphData", "m_ObjectId": nid(),
             "m_Properties": [{"m_Id": p["m_ObjectId"]} for p in self.props], "m_Keywords": [], "m_Dropdowns": [],
             "m_CategoryData": [{"m_Id": cat["m_ObjectId"]}], "m_Nodes": [{"m_Id": n["m_ObjectId"]} for n in self.nodes],
             "m_GroupDatas": [], "m_StickyNoteDatas": [], "m_Edges": self.edges,
             "m_VertexContext": {"m_Position": {"x": 0.0, "y": 0.0}, "m_Blocks": [{"m_Id": n["m_ObjectId"]} for n in self.vblocks]},
             "m_FragmentContext": {"m_Position": {"x": 0.0, "y": 200.0}, "m_Blocks": [{"m_Id": n["m_ObjectId"]} for n in self.fblocks]},
             "m_PreviewData": {"serializedMesh": {"m_SerializedMesh": "{\"mesh\":{\"instanceID\":0}}", "m_Guid": ""}, "preventRotation": False},
             "m_Path": "BikiniBottom", "m_GraphPrecision": 1, "m_PreviewMode": 2, "m_OutputNode": {"m_Id": ""},
             "m_SubDatas": [], "m_ActiveTargets": [{"m_Id": tgt["m_ObjectId"]}]}
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps(g, indent=4))
            for o in self.objs: f.write("\n\n" + json.dumps(o, indent=4))
            f.write("\n\n")

def emission_pulse(path):
    g = Graph(); g.master()
    base = g.color_prop("BaseColor", [1.0, 0.95, 0.8, 1.0], main=True)
    emis = g.color_prop("EmissionColor", [4.0, 3.4, 1.8, 1.0], hdr=True)
    speed = g.float_prop("PulseSpeed", 2.0)
    pmin = g.float_prop("PulseMin", 0.35, (0.0, 1.0))
    smooth = g.float_prop("Smoothness", 0.6, (0.0, 1.0))
    nb = g.prop_node(base, -500, 200); g.link(nb, 0, g.fbase, 0)
    ns = g.prop_node(smooth, -500, 420); g.link(ns, 0, g.fsmooth, 0)
    t = g.time(-1300, 600); sp = g.prop_node(speed, -1300, 760)
    m1 = g.multiply(-1100, 620); g.link(t, 0, m1, 0); g.link(sp, 0, m1, 1)
    s = g.sine(-900, 620); g.link(m1, 2, s, 0)
    r = g.remap(-700, 620, (-1.0, 1.0), (0.0, 1.0)); g.link(s, 1, r, 0)      # 0..1
    # pulse = PulseMin + (1 - PulseMin) * r   ->  lerp(PulseMin, 1, r)
    pm = g.prop_node(pmin, -700, 820)
    lerp = g.node("LerpNode", "Lerp", -450, 640, [g.dyn(0, "A", False), g.dyn(1, "B", False, 1.0), g.dyn(2, "T", False), g.dyn(3, "Out", True)])
    g.link(pm, 0, lerp, 0); g.link(r, 3, lerp, 2)
    ne = g.prop_node(emis, -450, 520)
    m2 = g.multiply(-250, 560); g.link(ne, 0, m2, 0); g.link(lerp, 3, m2, 1)
    g.link(m2, 2, g.femis, 0)
    g.save(path)

def seaweed_wave(path):
    g = Graph(); g.master()
    base = g.color_prop("BaseColor", [0.25, 0.65, 0.3, 1.0], main=True)
    amp = g.float_prop("WaveAmplitude", 0.12)
    speed = g.float_prop("WaveSpeed", 1.6)
    freq = g.float_prop("WaveFrequency", 1.5)
    smooth = g.float_prop("Smoothness", 0.35, (0.0, 1.0))
    nb = g.prop_node(base, -500, 200); g.link(nb, 0, g.fbase, 0)
    ns = g.prop_node(smooth, -500, 420); g.link(ns, 0, g.fsmooth, 0)
    pos = g.node("PositionNode", "Position", -1700, -300, [g.slot("Vector3MaterialSlot", 0, "Out", True, {"x": 0.0, "y": 0.0, "z": 0.0}, {"x": 0.0, "y": 0.0, "z": 0.0})],
                 {"m_Space": 0, "m_PositionSource": 0, "synonyms": ["location"]}, version=1)
    sp = g.node("SplitNode", "Split", -1480, -300, [g.dyn(0, "In", False), g.v1(1, "R", True), g.v1(2, "G", True), g.v1(3, "B", True), g.v1(4, "A", True)])
    g.link(pos, 0, sp, 0)
    t = g.time(-1480, -60); nsp = g.prop_node(speed, -1480, 80)
    m1 = g.multiply(-1250, -60); g.link(t, 0, m1, 0); g.link(nsp, 0, m1, 1)        # Time*Speed
    nf = g.prop_node(freq, -1480, 180)
    m2 = g.multiply(-1250, 120); g.link(sp, 2, m2, 0); g.link(nf, 0, m2, 1)        # height*Freq
    a1 = g.addn(-1050, 20); g.link(m1, 2, a1, 0); g.link(m2, 2, a1, 1)
    s = g.sine(-880, 20); g.link(a1, 2, s, 0)
    na = g.prop_node(amp, -880, 160)
    m3 = g.multiply(-700, 40); g.link(s, 1, m3, 0); g.link(na, 0, m3, 1)          # sin*Amp
    m4 = g.multiply(-540, 40); g.link(m3, 2, m4, 0); g.link(sp, 2, m4, 1)         # *height (akar diam)
    a2 = g.addn(-380, -200); g.link(sp, 1, a2, 0); g.link(m4, 2, a2, 1)           # x + offset
    a3 = g.addn(-380, -40); g.link(sp, 3, a3, 0); g.link(m4, 2, a3, 1)            # z + offset (diagonal sway)
    cmb = g.node("CombineNode", "Combine", -200, -200, [g.v1(0, "R", False), g.v1(1, "G", False), g.v1(2, "B", False), g.v1(3, "A", False),
        g.slot("Vector4MaterialSlot", 4, "RGBA", True, {k: 0.0 for k in "xyzw"}, {k: 0.0 for k in "xyzw"}),
        g.slot("Vector3MaterialSlot", 5, "RGB", True, {"x": 0.0, "y": 0.0, "z": 0.0}, {"x": 0.0, "y": 0.0, "z": 0.0}),
        g.slot("Vector2MaterialSlot", 6, "RG", True, {"x": 0.0, "y": 0.0}, {"x": 0.0, "y": 0.0})])
    g.link(a2, 2, cmb, 0); g.link(sp, 2, cmb, 1); g.link(a3, 2, cmb, 2)
    g.link(cmb, 5, g.vpos, 0)
    g.save(path, render_face=0)   # Both (rumput laut tipis, dua sisi)

if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    emission_pulse(os.path.join(out, "SG_EmissionPulse.shadergraph"))
    seaweed_wave(os.path.join(out, "SG_SeaweedWave.shadergraph"))
    print("ok")
