package app.pwhs.blockads.ui.mlclassifier

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.pwhs.blockads.R
import app.pwhs.blockads.ui.event.UiEventEffect
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import org.koin.androidx.compose.koinViewModel

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun MlClassifierScreen(
    onNavigateBack: () -> Unit,
    showBackButton: Boolean = true,
    viewModel: MlClassifierViewModel = koinViewModel()
) {
    val uiState by viewModel.uiState.collectAsStateWithLifecycle()
    var showAddDialog by remember { mutableStateOf(false) }

    UiEventEffect(viewModel.events)

    LaunchedEffect(viewModel) {
        while (isActive) {
            viewModel.processIntent(MlClassifierUiIntent.Refresh)
            delay(1_000)
        }
    }

    Scaffold(
        modifier = Modifier.fillMaxSize(),
        containerColor = MaterialTheme.colorScheme.background,
        topBar = {
            TopAppBar(
                title = {
                    Text(
                        stringResource(R.string.settings_ml_classifier_title),
                        fontWeight = FontWeight.Bold
                    )
                },
                navigationIcon = {
                    if (showBackButton) {
                        IconButton(onClick = onNavigateBack) {
                            Icon(
                                imageVector = Icons.AutoMirrored.Filled.ArrowBack,
                                contentDescription = stringResource(R.string.ml_classifier_close)
                            )
                        }
                    }
                },
                colors = TopAppBarDefaults.topAppBarColors(
                    containerColor = MaterialTheme.colorScheme.background
                )
            )
        }
    ) { innerPadding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 16.dp, vertical = 8.dp)
        ) {
            MlClassifierStatusCard(uiState = uiState)
            Spacer(modifier = Modifier.height(20.dp))
            MlClassifierControlsSection(
                uiState = uiState,
                onIntent = viewModel::processIntent
            )
            Spacer(modifier = Modifier.height(20.dp))
            MlClassifierPauseSection(
                uiState = uiState,
                onIntent = viewModel::processIntent
            )
            Spacer(modifier = Modifier.height(20.dp))
            MlClassifierExceptionsSection(
                uiState = uiState,
                onAddClick = { showAddDialog = true },
                onIntent = viewModel::processIntent
            )
            Spacer(modifier = Modifier.height(20.dp))
            MlClassifierDynamicRulesSection(
                uiState = uiState,
                onIntent = viewModel::processIntent
            )
            Spacer(modifier = Modifier.height(24.dp))
        }
    }

    if (showAddDialog) {
        MlExceptionDialog(
            onDismiss = { showAddDialog = false },
            onAdd = { domain ->
                viewModel.processIntent(MlClassifierUiIntent.AddException(domain))
                showAddDialog = false
            }
        )
    }
}
