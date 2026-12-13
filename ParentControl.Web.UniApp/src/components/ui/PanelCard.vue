<script setup lang="ts">
// 带标题的白色面板。右上角可以放操作（一个文字链）。内容区会撑满面板高度，并排的面板因此一样高。
import NativeTag from './NativeTag'

defineProps<{
  title?: string
  description?: string
  bodyClass?: string
}>()
</script>

<template>
  <view class="app-panel">
    <view v-if="title || $slots.action" class="app-panel__head">
      <view class="min-w-0">
        <NativeTag v-if="title" tag="h2" class="t-card app-panel__title">
          {{ title }}
        </NativeTag>
        <view v-if="description" class="t-small muted mt-0.5">
          {{ description }}
        </view>
      </view>
      <view v-if="$slots.action" class="app-panel__action">
        <slot name="action" />
      </view>
    </view>
    <view class="app-panel__body" :class="bodyClass">
      <slot />
    </view>
  </view>
</template>
