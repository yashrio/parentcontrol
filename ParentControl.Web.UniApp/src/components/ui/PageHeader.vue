<script setup lang="ts">
// 每个页面顶部的标题：真实的一级标题（h1），用工具包的大字。右边可以放这个页面的主要操作。
import NativeTag from '@/components/ui/NativeTag'

defineProps<{
  title: string
  description?: string
  // 标题上面的一行小字，说明这是哪个页面
  eyebrow?: string
}>()
</script>

<template>
  <NativeTag tag="header" class="page-head">
    <view class="min-w-0">
      <view v-if="eyebrow" class="t-label muted">
        {{ eyebrow }}
      </view>
      <NativeTag tag="h1" class="t-h2 page-head__title">
        {{ title }}
      </NativeTag>
      <slot name="facts" />
      <NativeTag v-if="description" tag="p" class="t-lead muted page-head__lead">
        {{ description }}
      </NativeTag>
    </view>
    <view v-if="$slots.action" class="page-head__actions">
      <slot name="action" />
    </view>
  </NativeTag>
</template>
