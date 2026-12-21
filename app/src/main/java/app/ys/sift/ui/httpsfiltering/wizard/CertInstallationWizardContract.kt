package app.ys.sift.ui.httpsfiltering.wizard

import android.content.Intent
import android.net.Uri
import app.ys.sift.ui.httpsfiltering.CertStatus

enum class WizardStep(val stepIndex: Int, val titleRes: Int) {
    EXPLANATION(0, app.ys.sift.R.string.https_filtering_title),
    SECURITY(1, app.ys.sift.R.string.https_wizard_security_title),
    SAVE_CA(2, app.ys.sift.R.string.https_filtering_step1_title),
    INSTALL_CA(3, app.ys.sift.R.string.https_filtering_step2_title),
    VERIFY(4, app.ys.sift.R.string.https_filtering_step3_title)
}

data class CertInstallationWizardUiState(
    val currentStep: WizardStep = WizardStep.EXPLANATION,
    val certStatus: CertStatus = CertStatus.UNKNOWN,
    val isCertExported: Boolean = false,
    val fileName: String = "Sift-RootCA.crt",
    val installSteps: List<String> = emptyList(),
    val brandName: String = ""
)

sealed interface CertInstallationWizardUiIntent {
    data object NextStep : CertInstallationWizardUiIntent
    data object PrevStep : CertInstallationWizardUiIntent
    data class GoToStep(val step: WizardStep) : CertInstallationWizardUiIntent
    data object ExportCert : CertInstallationWizardUiIntent
    data class ExportCertToUri(val uri: Uri) : CertInstallationWizardUiIntent
    data object OpenSecuritySettings : CertInstallationWizardUiIntent
    data object VerifyCert : CertInstallationWizardUiIntent
    data object FinishWizard : CertInstallationWizardUiIntent
}

sealed interface CertInstallationWizardUiEffect {
    data class ShowSnackbar(val message: String) : CertInstallationWizardUiEffect
    data class OpenSettings(val intent: Intent) : CertInstallationWizardUiEffect
    data object FinishAndNavigateBack : CertInstallationWizardUiEffect
    data class CopyToClipboard(val text: String) : CertInstallationWizardUiEffect
}
