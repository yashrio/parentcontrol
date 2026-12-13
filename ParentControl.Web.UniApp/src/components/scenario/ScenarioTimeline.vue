<script setup lang="ts">
import type { TimeSlot } from '@/types'
import { computed } from 'vue'

// 一天里的哪些时间可以用：一条 24 小时的横条，能用的时段是实心的。场景卡片上用。
// 是一个真正的 <svg>（读屏软件读 aria-label 里的那句话）。配色在 App.vue 的 .scenario-timeline__* 里：
// 这几块图形是拼字符串画出来的，组件自己的样式作用不到它们。
const props = withDefaults(defineProps<{
  // 允许使用的时段（时:分）
  slots?: TimeSlot[]
  // 没有开时段限制时整天都能用
  allDay?: boolean
}>(), {
  slots: () => [],
  allDay: false,
})

function toHour(text: string) {
  const [hour, minute] = text.split(':').map(Number)
  return (hour || 0) + (minute || 0) / 60
}

const shown = computed(() => (props.allDay ? [] : props.slots ?? []))

const label = computed(() => {
  if (props.allDay) {
    return '全天都能用'
  }
  if (!shown.value.length) {
    return '没有可用时段'
  }
  return `${shown.value.map(slot => `${slot.startTime} 到 ${slot.endTime}`).join('、')}可以用`
})

// 画法：横条 240 宽、12 高；刻度 0、6、12、18、24 点写在横条下面
const X = (time: string) => Math.min(240, Math.max(0, toHour(time) * 10))
function rect(x: number, width: number, cls: string) {
  return `<rect class="${cls}" x="${x.toFixed(1)}" y="0" width="${Math.max(1, width).toFixed(1)}" height="12" rx="3" />`
}

const markup = computed(() => {
  const parts: string[] = [rect(0, 240, 'scenario-timeline__track')]
  if (props.allDay) {
    parts.push(rect(0, 240, 'scenario-timeline__on'))
  }
  else {
    for (const slot of shown.value) {
      const start = X(slot.startTime)
      const end = X(slot.endTime)
      // 结束时间早于或等于开始时间，当作用到当天结束
      parts.push(rect(start, end > start ? end - start : 240 - start, 'scenario-timeline__on'))
    }
  }
  for (const hour of [0, 6, 12, 18, 24]) {
    parts.push(`<text class="scenario-timeline__tick" x="${hour * 10}" y="22" text-anchor="${hour === 0 ? 'start' : (hour === 24 ? 'end' : 'middle')}">${hour}</text>`)
  }
  return parts.join('')
})
</script>

<template>
  <svg
    class="scenario-timeline"
    viewBox="0 0 240 23"
    role="img"
    :aria-label="label"
    v-html="markup"
  />
</template>
