package app.ys.sifttv.update

import app.ys.sifttv.data.datastore.TvPreferences
import org.koin.android.ext.koin.androidContext
import org.koin.dsl.module

val tvUpdateModule = module {
    single<TvUpdateController> {
        StoreTvUpdateController(
            context = androidContext(),
            httpClient = get(),
            prefs = get<TvPreferences>(),
        )
    }
}
