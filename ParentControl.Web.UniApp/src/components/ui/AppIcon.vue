<script setup lang="ts">
// 界面图标：页面上是真实的 <svg> 元素，线条跟着文字的颜色变。
// 图标文件是工具包的 icons.mjs fetch ui:<name> 取出来的（Lucide 线条图标，ISC 许可），放在 src/assets/icons。
import { computed } from 'vue'

const props = withDefaults(defineProps<{
  name: string
  // 尺寸，单位像素
  size?: number
  // 有可读含义时写上（例如“已锁定”）；只是装饰就留空，读屏软件会跳过它
  label?: string
}>(), {
  size: 20,
  label: '',
})

const sources: Record<string, string> = {}
for (const [file, source] of Object.entries(import.meta.glob('../../assets/icons/ui-*.svg', { query: '?raw', import: 'default', eager: true }) as Record<string, string>)) {
  const name = /ui-([a-z0-9-]+).svg$/.exec(file)?.[1]
  if (name) {
    sources[name] = source
  }
}

// 只要 <svg> 里面的内容，外层由下面这个 <svg> 来画（这样尺寸和线宽是统一的）
const markup = computed(() => {
  const source = sources[props.name] ?? ''
  return source.replace(/^[\s\S]*?<svg[^>]*>/, '').replace(/<\/svg>\s*$/, '')
})
</script>

<template>
  <svg
    class="app-icon shrink-0"
    :width="size"
    :height="size"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="2"
    stroke-linecap="round"
    stroke-linejoin="round"
    :role="label ? 'img' : undefined"
    :aria-label="label || undefined"
    :aria-hidden="label ? undefined : 'true'"
    v-html="markup"
  />
</template>
