<script setup lang="ts">
import { useTitle } from './title'

useTitle('There is no such page')
</script>

<template>
    <main id="content" class="page stack" tabindex="-1">
        <h1 tabindex="-1">There is no such page</h1>
        <p>The address may be mistyped, or from an older version. <RouterLink to="/">Go to the library</RouterLink>.</p>
    </main>
</template>
