<?php
namespace Copyblock\WordPress;

defined( 'ABSPATH' ) || exit;

add_action( 'admin_init', static function () {
    register_setting( 'copyblock', OPTION, [
        'type' => 'array',
        'default' => [],
        'show_in_rest' => false,
        'sanitize_callback' => static function ( $values ) {
            $previous = get_option( OPTION, [] );
            if ( ! is_array( $values ) || ! current_user_can( 'manage_options' ) ) {
                return $previous;
            }
            $ids = [];
            foreach ( $values as $value ) {
                if ( $value === '' ) {
                    continue;
                }
                $id = filter_var( $value, FILTER_VALIDATE_INT, [ 'options' => [ 'min_range' => 1 ] ] );
                if ( ! $id || get_post_type( $id ) !== 'page' || get_post_status( $id ) !== 'publish' ) {
                    add_settings_error( OPTION, 'invalid', 'The page list changed. Check your selections and save again.' );
                    return $previous;
                }
                $ids[] = $id;
            }
            if ( array_diff( $ids, $previous ) && setup_problems() ) {
                add_settings_error( OPTION, 'setup', 'Finish server setup before adding pages.' );
                return $previous;
            }
            return array_values( array_unique( $ids ) );
        },
    ] );
} );

add_action( 'admin_menu', static function () {
    $screen = add_options_page( 'Copyblock', 'Copyblock', 'manage_options', 'copyblock', __NAMESPACE__ . '\\settings_page' );
    if ( $screen ) {
        add_action( 'admin_print_styles-' . $screen, static function () {
            wp_enqueue_style( 'copyblock-settings', plugins_url( 'settings.css', __FILE__ ), [], '0.1.0' );
        } );
    }
} );

function settings_page(): void {
    if ( ! current_user_can( 'manage_options' ) ) {
        return;
    }
    $selected = get_option( OPTION, [] );
    $pages = get_pages( [ 'post_status' => 'publish', 'sort_column' => 'post_title', 'hierarchical' => false ] );
    ?>
    <div class="wrap cb-settings">
        <h1>Copyblock</h1>
        <?php foreach ( setup_problems() as $problem ) : ?>
            <div class="notice notice-error inline"><p><?php echo esc_html( $problem ); ?></p></div>
        <?php endforeach; ?>
        <form method="post" action="options.php">
            <?php settings_fields( 'copyblock' ); ?>
            <fieldset>
                <legend>Which pages should use the visitor check?</legend>
                <p>Start with one page. In <strong>Observe</strong> mode visitors see the page as usual.
                    Switch the local service to <strong>Enforce</strong> when you’re ready to show the check.</p>
                <p class="cb-note">Keep a contact page public. If the service stops, selected pages become unavailable in either mode.</p>
                <input type="hidden" name="<?php echo esc_attr( OPTION ); ?>[]" value="">
                <div class="cb-pages">
                    <?php if ( ! $pages ) : ?>
                        <p>Publish a page to see it here.</p>
                    <?php endif; ?>
                    <?php foreach ( $pages as $page ) : ?>
                        <label>
                            <input type="checkbox" name="<?php echo esc_attr( OPTION ); ?>[]"
                                value="<?php echo esc_attr( $page->ID ); ?>" <?php checked( in_array( $page->ID, $selected, true ) ); ?>>
                            <span>
                                <strong><?php echo esc_html( $page->post_title ?: '(Untitled)' ); ?></strong>
                                <small><?php echo esc_html( wp_make_link_relative( get_permalink( $page ) ) ); ?></small>
                            </span>
                        </label>
                    <?php endforeach; ?>
                </div>
            </fieldset>
            <p>Clear every selection and save to turn off the check.</p>
            <?php submit_button(); ?>
        </form>
        <h2>Before switching to Enforce</h2>
        <p>Exclude these pages and <code>/_copyblock/check</code> from page caches and your CDN.
            Check other copies in search, feeds, the REST API and media uploads separately.</p>
    </div>
    <?php
}
