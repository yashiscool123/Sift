package app.pwhs.blockads.ui.filter.component

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.grid.LazyGridScope
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import app.pwhs.blockads.ui.component.milkyGlass
import app.pwhs.shared.data.entities.FilterList

fun LazyListScope.filterListItems(
    filters: List<FilterList>,
    onToggle: (FilterList) -> Unit,
    onFilterClick: (Long) -> Unit,
    starredUrls: Set<String> = emptySet(),
    onToggleStar: ((FilterList) -> Unit)? = null,
    onDelete: ((FilterList) -> Unit)? = null
) {
    itemsIndexed(
        items = filters,
        key = { _, filter -> filter.id },
        contentType = { _, _ -> "filter_item" }
    ) { index, filter ->
        val shape = when {
            filters.size == 1 -> RoundedCornerShape(16.dp)
            index == 0 -> RoundedCornerShape(topStart = 16.dp, topEnd = 16.dp)
            index == filters.lastIndex -> RoundedCornerShape(bottomStart = 16.dp, bottomEnd = 16.dp)
            else -> RoundedCornerShape(0.dp)
        }

        Surface(
            modifier = Modifier.fillMaxWidth().milkyGlass(shape),
            shape = shape,
            color = Color.Transparent
        ) {
            Column {
                FilterItem(
                    filter = filter,
                    onToggle = { onToggle(filter) },
                    onDelete = onDelete?.let { { it(filter) } },
                    isStarred = starredUrls.contains(filter.url),
                    onToggleStar = onToggleStar?.let { { it(filter) } },
                    onClick = { onFilterClick(filter.id) }
                )
                if (index < filters.lastIndex) {
                    HorizontalDivider(
                        modifier = Modifier.padding(horizontal = 16.dp),
                        color = MaterialTheme.colorScheme.outline.copy(alpha = 0.1f)
                    )
                }
            }
        }
    }
}

fun LazyGridScope.filterGridItems(
    filters: List<FilterList>,
    onToggle: (FilterList) -> Unit,
    onFilterClick: (Long) -> Unit,
    starredUrls: Set<String> = emptySet(),
    onToggleStar: ((FilterList) -> Unit)? = null,
    onDelete: ((FilterList) -> Unit)? = null
) {
    items(
        items = filters,
        key = { it.id },
        contentType = { "filter_item" }
    ) { filter ->
        val shape = RoundedCornerShape(16.dp)
        Surface(
            modifier = Modifier
                .fillMaxWidth()
                .fillMaxHeight()
                .milkyGlass(shape),
            shape = shape,
            color = Color.Transparent
        ) {
            FilterItem(
                filter = filter,
                onToggle = { onToggle(filter) },
                onDelete = onDelete?.let { { it(filter) } },
                isStarred = starredUrls.contains(filter.url),
                onToggleStar = onToggleStar?.let { { it(filter) } },
                onClick = { onFilterClick(filter.id) }
            )
        }
    }
}

@Composable
fun FilterListCard(
    filters: List<FilterList>,
    onToggle: (FilterList) -> Unit,
    onFilterClick: (Long) -> Unit,
    onDelete: ((FilterList) -> Unit)? = null,
    starredUrls: Set<String> = emptySet(),
    onToggleStar: ((FilterList) -> Unit)? = null,
    modifier: Modifier = Modifier
) {
    if (filters.isEmpty()) return

    val shape = RoundedCornerShape(16.dp)
    Card(
        modifier = modifier.fillMaxWidth().milkyGlass(shape),
        colors = CardDefaults.cardColors(containerColor = Color.Transparent),
        shape = shape
    ) {
        Column {
            filters.forEachIndexed { index, filter ->
                FilterItem(
                    filter = filter,
                    onToggle = { onToggle(filter) },
                    onDelete = onDelete?.let { { it(filter) } },
                    isStarred = starredUrls.contains(filter.url),
                    onToggleStar = onToggleStar?.let { { it(filter) } },
                    onClick = { onFilterClick(filter.id) }
                )
                if (index < filters.lastIndex) {
                    HorizontalDivider(
                        modifier = Modifier.padding(horizontal = 16.dp),
                        color = MaterialTheme.colorScheme.outline.copy(alpha = 0.1f)
                    )
                }
            }
        }
    }
}
