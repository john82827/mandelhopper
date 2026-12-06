// SPDX-License-Identifier: GPL-3.0-or-later
// 唯讀：GhFileUpgrade --probe-fields <file.gh>：每個 Field Join／Boolean／Field Place／Field Transform 的輸入 Field
// 是什麼（節點、是否 Hybrid、啟用的公式欄位），以及輸出能否用原版 kernel。
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

static class FieldProbe
{
    public static int Run(GH_Document doc)
    {
        foreach (var c in doc.Objects.OfType<GH_Component>().Where(o => o is FieldJoinComponent or BooleanFieldSettings or FieldPlaceComponent or FieldTransformComponent))
        {
            FormulaMigration.SolveUpstream(c);
            var group = doc.Objects.OfType<Grasshopper.Kernel.Special.GH_Group>().FirstOrDefault(g => g.ObjectIDs.Contains(c.InstanceGuid))?.NickName ?? "";
            var outField = c.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
            Console.WriteLine($"== {c.Name} {c.InstanceGuid.ToString()[..8]}（群組 {group}）：輸出 {(outField?.OfficialPatch is null ? "沒有補丁" : outField.OfficialPatch.Expressible ? "可用原版" : string.Join("；", outField.OfficialPatch.Unexpressible))}");
            foreach (var input in c.Params.Input.Where(p => p.Access != GH_ParamAccess.item || p is FieldParameter))
                foreach (var goo in input.VolatileData.AllData(true).OfType<FieldGoo>().Take(3))
                {
                    var f = goo.Value; var e = f.OfficialPatch is { } op ? op.Entries.ToList() : new List<OfficialPatchEntry>();
                    string Get(string k) => e.LastOrDefault(x => x.Key == k)?.Value ?? "-";
                    var formulas = Enumerable.Range(1, 9).Select(k => (k, f: Get("formula_" + k))).Where(x => x.f is not "-" and not "0").Select(x => $"{x.k}:{x.f}");
                    Console.WriteLine($"   {input.NickName} 根節點 {f.Root.GetType().Name}；hybrid_fractal_enable {Get("hybrid_fractal_enable")}；公式欄位 {string.Join(" ", formulas)}；來源 {string.Join(",", input.Sources.Select(s => s.Attributes.GetTopLevel.DocObject.Name))}");
                }
        }
        return 0;
    }
}
