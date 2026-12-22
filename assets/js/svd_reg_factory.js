export function mkReg(name, offset, val, reset, access, fields) {
  return { name, offset, val, reset, access: access || "RW", fields: fields || [
    { name: "EN", bit: 0, width: 1, desc: "模块使能", enums: { 0: "禁用", 1: "使能" } },
    { name: "MODE", bit: 1, width: 2, desc: "工作模式", enums: { 0: "标准", 1: "快速", 2: "复用功能" } },
    { name: "IE", bit: 4, width: 1, desc: "中断使能", enums: { 0: "已屏蔽", 1: "使能" } }
  ]};
}
